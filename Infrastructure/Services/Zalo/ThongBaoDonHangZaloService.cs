using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Core.Interfaces;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Infrastructure.Services.Zalo;

/// <summary>
/// Cài đặt IThongBaoDonHangService bằng Zalo ZNS:
/// - Khách đặt đơn thành công → xếp tin "đơn mới" gửi các số Zalo của shop (+ tin "xác nhận đơn" cho khách nếu có cấu hình mẫu).
/// - Shop chuyển đơn sang "Đang giao" → xếp tin "đang giao" gửi số điện thoại đặt hàng.
/// Chỉ XẾP vào hàng đợi (bảng TinNhanZalos) rồi đánh thức tiến trình nền, nên trang web không phải chờ Zalo trả lời.
/// Tắt "Gửi tự động" hoặc chưa nhập ID mẫu thì bỏ qua (chỉ ghi log).
/// </summary>
public class ThongBaoDonHangZaloService : IThongBaoDonHangService
{
    private readonly ThaiBeerDbContext _context;
    private readonly CauHinhZaloService _cauHinh;
    private readonly TinHieuGuiZalo _tinHieu;
    private readonly ILogger<ThongBaoDonHangZaloService> _logger;

    public ThongBaoDonHangZaloService(ThaiBeerDbContext context, CauHinhZaloService cauHinh, TinHieuGuiZalo tinHieu, ILogger<ThongBaoDonHangZaloService> logger)
    {
        _context = context;
        _cauHinh = cauHinh;
        _tinHieu = tinHieu;
        _logger = logger;
    }

    public async Task DonMoiAsync(DonHang donHang)
    {
        var ch = await _cauHinh.LayAsync();
        if (!ch.BatTuDong) { _logger.LogInformation("[Zalo] Tắt gửi tự động, bỏ qua đơn mới {Ma}.", donHang.MaDonHang); return; }

        if (!string.IsNullOrWhiteSpace(ch.MauDonMoiShop))
            foreach (var sdt in ch.DanhSachSdtShop)
                XepTin(donHang, LoaiTinZalo.DonMoiShop, sdt, ch.MauDonMoiShop!, DuLieuDonMoiShop(donHang));

        var sdtKhach = SoZalo.ChuanHoa(donHang.SoDienThoai);
        if (!string.IsNullOrWhiteSpace(ch.MauXacNhanKhach) && sdtKhach != null)
            XepTin(donHang, LoaiTinZalo.XacNhanKhach, sdtKhach, ch.MauXacNhanKhach!, DuLieuKhach(donHang));

        await LuuVaDanhThucAsync();
    }

    public async Task DoiTrangThaiAsync(DonHang donHang, string trangThaiCu)
    {
        if (donHang.TrangThai != TrangThaiDonHang.DangGiao) return;

        var ch = await _cauHinh.LayAsync();
        if (!ch.BatTuDong || string.IsNullOrWhiteSpace(ch.MauDangGiaoKhach)) return;

        var sdtKhach = SoZalo.ChuanHoa(donHang.SoDienThoai);
        if (sdtKhach == null) { _logger.LogWarning("[Zalo] Đơn {Ma}: số điện thoại không hợp lệ để gửi Zalo.", donHang.MaDonHang); return; }

        // Chuyển qua lại "Đang giao" nhiều lần không gửi trùng cho khách (mỗi tin ZNS đều tính phí).
        // Tin trước bị Lỗi thì vẫn cho xếp tin mới.
        var daCo = await _context.TinNhanZalos.AnyAsync(t => t.DonHangId == donHang.Id
            && t.Loai == LoaiTinZalo.DangGiaoKhach && t.TrangThai != TrangThaiTinZalo.Loi);
        if (daCo) { _logger.LogInformation("[Zalo] Đơn {Ma} đã có tin đang giao, không gửi lại.", donHang.MaDonHang); return; }

        XepTin(donHang, LoaiTinZalo.DangGiaoKhach, sdtKhach, ch.MauDangGiaoKhach!, DuLieuKhach(donHang));
        await LuuVaDanhThucAsync();
    }

    // ---------- Tham số mẫu ZNS (tên tham số phải trùng khi tạo mẫu trên Zalo, kiểu Chuỗi) ----------

    /// <summary>Mẫu "đơn mới" gửi shop: ma_don, ten_khach, sdt_khach, dia_chi, san_pham, tong_tien, thoi_gian.</summary>
    public static Dictionary<string, string> DuLieuDonMoiShop(DonHang don) => new()
    {
        ["ma_don"] = Cat(don.MaDonHang, 30),
        ["ten_khach"] = Cat(don.HoTen, 30),
        ["sdt_khach"] = Cat(don.SoDienThoai, 15),
        ["dia_chi"] = Cat(don.DiaChi, 200),
        ["san_pham"] = Cat(string.Join(", ", don.ChiTiets.OrderBy(c => c.Id).Select(c => $"{c.TenSanPham} x{c.SoLuong}")), 200),
        ["tong_tien"] = Cat(TongTien(don), 30),
        ["thoi_gian"] = don.NgayTao.AddHours(7).ToString("HH:mm dd/MM/yyyy")
    };

    /// <summary>Mẫu gửi khách (xác nhận / đang giao): ten_khach, ma_don, tong_tien, dia_chi, ma_van_don.</summary>
    public static Dictionary<string, string> DuLieuKhach(DonHang don) => new()
    {
        ["ten_khach"] = Cat(don.HoTen, 30),
        ["ma_don"] = Cat(don.MaDonHang, 30),
        ["tong_tien"] = Cat(TongTien(don), 30),
        ["dia_chi"] = Cat(don.DiaChi, 200),
        ["ma_van_don"] = Cat(string.IsNullOrWhiteSpace(don.MaVanDon) ? "Shop sẽ báo sau" : don.MaVanDon!, 50)
    };

    private void XepTin(DonHang don, string loai, string sdt84, string templateId, Dictionary<string, string> duLieu)
    {
        _context.TinNhanZalos.Add(new TinNhanZalo
        {
            DonHangId = don.Id,
            Loai = loai,
            SoDienThoai = sdt84,
            TemplateId = templateId.Trim(),
            DuLieuJson = JsonSerializer.Serialize(duLieu),
            TrangThai = TrangThaiTinZalo.ChoGui,
            GuiLuc = DateTime.UtcNow,
            NgayTao = DateTime.UtcNow
        });
    }

    private async Task LuuVaDanhThucAsync()
    {
        await _context.SaveChangesAsync();
        _tinHieu.DanhThuc();
    }

    private static string TongTien(DonHang don) => don.TongTien.HasValue ? DinhDangTien.Vnd(don.TongTien.Value) : "Chờ báo giá";

    private static string Cat(string s, int toiDa) => s.Length <= toiDa ? s : s[..toiDa];
}

/// <summary>Đánh thức tiến trình gửi Zalo ngay khi có tin mới (không phải chờ tới lượt quét kế tiếp).</summary>
public class TinHieuGuiZalo
{
    private readonly SemaphoreSlim _tinHieu = new(0, 1);

    public void DanhThuc()
    {
        if (_tinHieu.CurrentCount == 0)
        {
            try { _tinHieu.Release(); } catch (SemaphoreFullException) { }
        }
    }

    public Task<bool> ChoAsync(TimeSpan toiDa, CancellationToken ct) => _tinHieu.WaitAsync(toiDa, ct);
}
