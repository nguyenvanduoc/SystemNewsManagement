using Microsoft.EntityFrameworkCore;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Infrastructure.Services;

/// <summary>Thông tin người nhận khách điền ở trang đặt hàng.</summary>
public record ThongTinNguoiNhan(string HoTen, string SoDienThoai, string? Email, string DiaChi, string? GhiChu);

/// <summary>
/// Nghiệp vụ giỏ hàng & đơn hàng:
/// - Tính lại giỏ hàng từ database (KHÔNG tin giá trình duyệt gửi lên).
/// - Tạo đơn hàng với giá được chụp lại tại thời điểm đặt.
/// - Tính lại tiền khi quản trị viên báo giá.
/// </summary>
public class DonHangService
{
    /// <summary>Giới hạn để chống dữ liệu rác: tối đa 50 sản phẩm khác nhau, mỗi sản phẩm tối đa 999.</summary>
    public const int SoDongToiDa = 50;
    public const int SoLuongToiDa = 999;

    private readonly ThaiBeerDbContext _context;
    private readonly CuaHangService _cuaHang;

    public DonHangService(ThaiBeerDbContext context, CuaHangService cuaHang)
    {
        _context = context;
        _cuaHang = cuaHang;
    }

    /// <summary>Tính giỏ hàng: lấy tên, ảnh, giá thật của từng sản phẩm đang bán, cộng tiền và phí ship.</summary>
    public async Task<KetQuaGioHang> TinhGioHangAsync(IEnumerable<DongGioHangYeuCau>? yeuCau)
    {
        // Gộp dòng trùng mã, bỏ dòng không hợp lệ, giới hạn số lượng
        var gop = (yeuCau ?? Enumerable.Empty<DongGioHangYeuCau>())
            .Where(d => d != null && d.Id > 0 && d.SoLuong > 0)
            .GroupBy(d => d.Id)
            .Select(g => new { Id = g.Key, SoLuong = Math.Min(SoLuongToiDa, g.Sum(x => x.SoLuong)) })
            .Take(SoDongToiDa)
            .ToList();

        var ketQua = new KetQuaGioHang();
        var mucPhiShip = await _cuaHang.LayMucPhiShipAsync();

        if (gop.Count > 0)
        {
            var ids = gop.Select(d => d.Id).ToList();
            var sanPhams = await _context.SanPhams.AsNoTracking()
                .Where(s => ids.Contains(s.Id) && s.TrangThaiHoatDong)
                .Select(s => new { s.Id, s.TenSanPham, s.DuongDanSlug, s.HinhAnhWebP, s.QuyCachDongGoi, s.GiaBan })
                .ToDictionaryAsync(s => s.Id);

            foreach (var d in gop)
            {
                if (!sanPhams.TryGetValue(d.Id, out var sp))
                {
                    ketQua.KhongConBan.Add(d.Id);
                    continue;
                }

                var donGia = sp.GiaBan is > 0 ? sp.GiaBan.Value : 0m;
                ketQua.Dong.Add(new DongGioHang
                {
                    Id = sp.Id,
                    Ten = sp.TenSanPham,
                    Slug = sp.DuongDanSlug,
                    Anh = sp.HinhAnhWebP,
                    AnhNho = AnhThuNho.Url(sp.HinhAnhWebP, 320),
                    QuyCach = sp.QuyCachDongGoi,
                    DonGia = donGia,
                    SoLuong = d.SoLuong,
                    ThanhTien = donGia * d.SoLuong
                });
            }
        }

        ketQua.TongSoLuong = ketQua.Dong.Sum(d => d.SoLuong);
        ketQua.TamTinh = ketQua.Dong.Sum(d => d.ThanhTien);
        ketQua.CoSanPhamChoBaoGia = ketQua.Dong.Any(d => d.ChoBaoGia);
        ketQua.NguongMienPhi = mucPhiShip.Where(m => m.PhiShip == 0).Select(m => (decimal?)m.DonToiThieu).Min();

        if (ketQua.Dong.Count > 0 && !ketQua.CoSanPhamChoBaoGia)
        {
            ketQua.PhiShip = CuaHangService.TinhPhiShip(ketQua.TamTinh, mucPhiShip);
            ketQua.TongTien = ketQua.PhiShip.HasValue ? ketQua.TamTinh + ketQua.PhiShip.Value : null;

            var mucTotHon = CuaHangService.TimMucTotHon(ketQua.TamTinh, mucPhiShip);
            ketQua.NguongTiepTheo = mucTotHon?.DonToiThieu;
            ketQua.PhiShipTiepTheo = mucTotHon?.PhiShip;
        }

        return ketQua;
    }

    /// <summary>Tạo đơn hàng từ giỏ đã tính lại. Đơn có sản phẩm chưa có giá sẽ ở trạng thái "Chờ báo giá".</summary>
    public async Task<DonHang> TaoDonHangAsync(KetQuaGioHang gio, ThongTinNguoiNhan nguoiNhan, string? diaChiIp)
    {
        if (gio.Dong.Count == 0)
            throw new InvalidOperationException("Giỏ hàng trống.");

        var trangThai = gio.CoSanPhamChoBaoGia ? TrangThaiDonHang.ChoBaoGia : TrangThaiDonHang.Moi;
        var bayGio = DateTime.UtcNow;

        var don = new DonHang
        {
            HoTen = nguoiNhan.HoTen.Trim(),
            SoDienThoai = nguoiNhan.SoDienThoai.Trim(),
            Email = string.IsNullOrWhiteSpace(nguoiNhan.Email) ? null : nguoiNhan.Email.Trim(),
            DiaChi = nguoiNhan.DiaChi.Trim(),
            GhiChu = string.IsNullOrWhiteSpace(nguoiNhan.GhiChu) ? null : nguoiNhan.GhiChu.Trim(),
            KenhBan = KenhBanHang.Website,
            TrangThai = trangThai,
            PhuongThucThanhToan = "COD",
            TamTinh = gio.TamTinh,
            PhiShip = gio.PhiShip,
            TongTien = gio.TongTien,
            DiaChiIp = diaChiIp,
            NgayTao = bayGio
        };

        foreach (var d in gio.Dong)
        {
            don.ChiTiets.Add(new ChiTietDonHang
            {
                SanPhamId = d.Id,
                TenSanPham = d.Ten,
                HinhAnh = d.Anh,
                QuyCach = d.QuyCach,
                DonGia = d.DonGia,
                SoLuong = d.SoLuong,
                ThanhTien = d.ThanhTien
            });
        }

        don.LichSus.Add(new LichSuDonHang
        {
            TrangThaiMoi = trangThai,
            GhiChu = "Khách đặt hàng trên website",
            NguoiThucHien = "Khách hàng",
            ThoiDiem = bayGio
        });

        _context.DonHangs.Add(don);

        // Mã đơn theo ngày có thể trùng nếu 2 khách đặt cùng lúc: chỉ mục UNIQUE chặn lại, thử mã kế tiếp
        for (var lan = 1; ; lan++)
        {
            don.MaDonHang = await TaoMaDonHangAsync(bayGio);
            try
            {
                await _context.SaveChangesAsync();
                return don;
            }
            catch (DbUpdateException) when (lan < 5)
            {
                await Task.Delay(Random.Shared.Next(20, 120));
            }
        }
    }

    /// <summary>
    /// Tính lại tiền của đơn sau khi quản trị viên sửa đơn giá / phí ship.
    /// phiShipNhapTay = NULL: tự tính theo cấu hình. Đơn còn dòng 0đ thì Tổng = NULL (chưa báo giá xong).
    /// </summary>
    public async Task TinhLaiTienAsync(DonHang don, decimal? phiShipNhapTay)
    {
        foreach (var d in don.ChiTiets)
            d.ThanhTien = d.DonGia * d.SoLuong;

        don.TamTinh = don.ChiTiets.Sum(d => d.ThanhTien);
        var conChoBaoGia = don.ChiTiets.Any(d => d.DonGia <= 0);

        if (phiShipNhapTay.HasValue)
            don.PhiShip = phiShipNhapTay.Value;
        else if (!conChoBaoGia)
            don.PhiShip = CuaHangService.TinhPhiShip(don.TamTinh, await _cuaHang.LayMucPhiShipAsync());
        else
            don.PhiShip = null;

        don.TongTien = !conChoBaoGia && don.PhiShip.HasValue ? don.TamTinh + don.PhiShip.Value : null;
    }

    /// <summary>Mã đơn: TB + yyMMdd theo giờ Việt Nam + số thứ tự 4 chữ số trong ngày (TB2612180001).</summary>
    private async Task<string> TaoMaDonHangAsync(DateTime utc)
    {
        var tienTo = "TB" + utc.AddHours(7).ToString("yyMMdd");
        var maLonNhat = await _context.DonHangs.AsNoTracking()
            .Where(d => d.MaDonHang.StartsWith(tienTo))
            .OrderByDescending(d => d.MaDonHang)
            .Select(d => d.MaDonHang)
            .FirstOrDefaultAsync();

        var soThuTu = maLonNhat != null && int.TryParse(maLonNhat[tienTo.Length..], out var n) ? n + 1 : 1;
        return tienTo + soThuTu.ToString("D4");
    }
}
