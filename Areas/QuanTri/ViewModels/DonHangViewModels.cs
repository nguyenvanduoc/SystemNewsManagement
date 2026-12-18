using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Areas.QuanTri.ViewModels;

/// <summary>Trang danh sách đơn hàng /quan-tri/don-hang.</summary>
public class DonHangDanhSachViewModel
{
    public IReadOnlyList<DonHang> DonHangs { get; set; } = new List<DonHang>();

    /// <summary>Số đơn theo từng trạng thái (trong khoảng ngày + từ khóa đang lọc), để hiện trên các tab.</summary>
    public IReadOnlyDictionary<string, int> DemTheoTrangThai { get; set; } = new Dictionary<string, int>();
    public int TongTatCa { get; set; }

    public string? TrangThai { get; set; }
    public string? TuKhoa { get; set; }
    public DateTime? TuNgay { get; set; }
    public DateTime? DenNgay { get; set; }

    public int Trang { get; set; } = 1;
    public int TongSoTrang { get; set; } = 1;
    public int TongKetQua { get; set; }

    /// <summary>Chuỗi query giữ bộ lọc khi chuyển tab / trang (không gồm trangThai, trang).</summary>
    public string QueryLoc(string? trangThai = null, int? trang = null)
    {
        var q = new List<string>();
        if (!string.IsNullOrEmpty(trangThai)) q.Add("trangThai=" + Uri.EscapeDataString(trangThai));
        if (!string.IsNullOrWhiteSpace(TuKhoa)) q.Add("tuKhoa=" + Uri.EscapeDataString(TuKhoa));
        if (TuNgay.HasValue) q.Add("tuNgay=" + TuNgay.Value.ToString("yyyy-MM-dd"));
        if (DenNgay.HasValue) q.Add("denNgay=" + DenNgay.Value.ToString("yyyy-MM-dd"));
        if (trang is > 1) q.Add("trang=" + trang);
        return q.Count == 0 ? "" : "?" + string.Join("&", q);
    }
}

/// <summary>Form báo giá / cập nhật tiền của đơn. Tiền nhập dạng chữ để gõ được "30.000".</summary>
public class DonHangCapNhatGiaViewModel
{
    public List<DongGiaNhap> Dong { get; set; } = new();

    /// <summary>Để trống = tự tính theo cấu hình phí ship.</summary>
    public string? PhiShip { get; set; }

    public string? GhiChuNoiBo { get; set; }

    /// <summary>Bấm "Lưu báo giá & xác nhận": lưu xong chuyển đơn sang Đã xác nhận (khi mọi dòng đã có giá).</summary>
    public bool XacNhanLuon { get; set; }
}

public class DongGiaNhap
{
    public int Id { get; set; }
    public string? DonGia { get; set; }
}

/// <summary>Trang Cấu hình phí ship /quan-tri/cau-hinh-ship.</summary>
public class CauHinhShipViewModel
{
    public List<MucPhiShipNhap> Muc { get; set; } = new();
    public string? LinkShopee { get; set; }
    public string? LinkTikTok { get; set; }
}

public class MucPhiShipNhap
{
    public string? DonToiThieu { get; set; }
    public string? PhiShip { get; set; }
    /// <summary>Mặc định false: ô checkbox bỏ tick thì trình duyệt không gửi gì lên.</summary>
    public bool TrangThaiHoatDong { get; set; }
}

/// <summary>Đọc số tiền người dùng gõ: "30.000", "30,000", "30000đ" → 30000. Trống / sai → NULL.</summary>
public static class DocTien
{
    public static decimal? Doc(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var so = new string(s.Where(char.IsDigit).ToArray());
        // Tối đa 12 chữ số (999 tỷ): nhân số lượng tối đa 999 vẫn nằm trong cột decimal(18,0), không gây lỗi tràn số
        if (so.Length == 0 || so.Length > 12) return null;
        return decimal.Parse(so);
    }
}

/// <summary>Màu nhãn trạng thái / kênh bán trên giao diện tối của trang Quản trị.</summary>
public static class MauDonHang
{
    public static string TrangThai(string? trangThai) => trangThai switch
    {
        Core.Domain.Common.TrangThaiDonHang.Moi => "bg-sky-500/10 text-sky-300 border-sky-500/30",
        Core.Domain.Common.TrangThaiDonHang.ChoBaoGia => "bg-amber-500/10 text-amber-300 border-amber-500/30",
        Core.Domain.Common.TrangThaiDonHang.DaXacNhan => "bg-indigo-500/10 text-indigo-300 border-indigo-500/30",
        Core.Domain.Common.TrangThaiDonHang.DangGiao => "bg-cyan-500/10 text-cyan-300 border-cyan-500/30",
        Core.Domain.Common.TrangThaiDonHang.HoanThanh => "bg-emerald-500/10 text-emerald-300 border-emerald-500/30",
        _ => "bg-stone-800 text-stone-400 border-stone-700"
    };

    public static string KenhBan(string? kenh) => kenh switch
    {
        Core.Domain.Common.KenhBanHang.Shopee => "bg-orange-500/10 text-orange-300 border-orange-500/30",
        Core.Domain.Common.KenhBanHang.TikTokShop => "bg-stone-100/10 text-stone-100 border-stone-400/30",
        _ => "bg-emerald-500/10 text-emerald-300 border-emerald-500/30"
    };
}

/// <summary>Trang Cấu hình Zalo /quan-tri/cau-hinh-zalo. Secret key và refresh token không bao giờ được hiện lại.</summary>
public class CauHinhZaloViewModel
{
    public bool BatTuDong { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(50)] public string? AppId { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(200)] public string? SecretKey { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(1000)] public string? RefreshToken { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(300)] public string? SdtShop { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(50)] public string? MauDonMoiShop { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(50)] public string? MauXacNhanKhach { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(50)] public string? MauDangGiaoKhach { get; set; }

    /// <summary>Trạng thái bật / tắt ĐÃ LƯU (khác BatTuDong là giá trị đang nhập trên form).</summary>
    public bool DangBatDaLuu { get; set; }
    public bool DaCoSecretKey { get; set; }
    public bool DaCoRefreshToken { get; set; }
    public DateTime? AccessTokenHetHan { get; set; }
    public DateTime? LanLamMoiCuoi { get; set; }
    public IReadOnlyList<TinNhanZalo> TinGanDay { get; set; } = new List<TinNhanZalo>();
}
