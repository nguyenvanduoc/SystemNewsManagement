using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThaiBeer.Core.Domain.Entities;

/// <summary>
/// Hàng đợi tin Zalo (ZNS) gửi tự động. Mỗi dòng là một tin cần gửi: lưu trong database nên khởi động lại
/// website không mất tin; tiến trình nền GuiZaloNenService gửi dần, thử lại khi lỗi, ngoài khung giờ thì để sau.
/// </summary>
[Table("TinNhanZalos")]
public class TinNhanZalo
{
    public int Id { get; set; }

    public int? DonHangId { get; set; }

    /// <summary>DonMoiShop | XacNhanKhach | DangGiaoKhach | GuiThu</summary>
    [Required, MaxLength(30), Column(TypeName = "varchar(30)")]
    public string Loai { get; set; } = string.Empty;

    /// <summary>Số nhận dạng 84xxxxxxxxx.</summary>
    [Required, MaxLength(15), Column(TypeName = "varchar(15)")]
    public string SoDienThoai { get; set; } = string.Empty;

    [Required, MaxLength(50), Column(TypeName = "varchar(50)")]
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>template_data dạng JSON.</summary>
    [Required]
    public string DuLieuJson { get; set; } = "{}";

    /// <summary>ChoGui | DaGui | Loi</summary>
    [Required, MaxLength(10), Column(TypeName = "varchar(10)")]
    public string TrangThai { get; set; } = TrangThaiTinZalo.ChoGui;

    public int SoLanThu { get; set; }

    /// <summary>Thời điểm (UTC) được gửi / thử lại tiếp theo.</summary>
    public DateTime GuiLuc { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    public string? KetQua { get; set; }

    [MaxLength(50), Column(TypeName = "varchar(50)")]
    public string? MsgId { get; set; }

    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public DateTime? DaGuiLuc { get; set; }

    [ForeignKey(nameof(DonHangId))]
    public virtual DonHang? DonHang { get; set; }
}

public static class TrangThaiTinZalo
{
    public const string ChoGui = "ChoGui";
    public const string DaGui = "DaGui";
    public const string Loi = "Loi";
}

public static class LoaiTinZalo
{
    public const string DonMoiShop = "DonMoiShop";
    public const string XacNhanKhach = "XacNhanKhach";
    public const string DangGiaoKhach = "DangGiaoKhach";
    public const string GuiThu = "GuiThu";

    public static string Ten(string loai) => loai switch
    {
        DonMoiShop => "Báo đơn mới cho shop",
        XacNhanKhach => "Xác nhận đơn cho khách",
        DangGiaoKhach => "Báo đang giao cho khách",
        GuiThu => "Gửi thử",
        _ => loai
    };
}
