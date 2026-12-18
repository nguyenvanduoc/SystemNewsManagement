using System.ComponentModel.DataAnnotations;
using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.ViewModels;

/// <summary>Form trang /dat-hang. Danh sách sản phẩm nằm trong GioHangJson (JS đọc từ giỏ hàng trên trình duyệt).</summary>
public class DatHangViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ và tên người nhận")]
    [MaxLength(150, ErrorMessage = "Họ tên không vượt quá 150 ký tự")]
    [Display(Name = "Họ và tên")]
    public string HoTen { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [MaxLength(20, ErrorMessage = "Số điện thoại không hợp lệ")]
    [RegularExpression(@"^\s*(\+?84|0)[\s.\-]*([0-9][\s.\-]*){8,10}$", ErrorMessage = "Số điện thoại không hợp lệ (vd 0912 345 678)")]
    [Display(Name = "Số điện thoại")]
    public string SoDienThoai { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ")]
    [MaxLength(150)]
    [Display(Name = "Email (không bắt buộc)")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ giao hàng")]
    [MaxLength(500, ErrorMessage = "Địa chỉ không vượt quá 500 ký tự")]
    [Display(Name = "Địa chỉ giao hàng")]
    public string DiaChi { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Ghi chú không vượt quá 1000 ký tự")]
    [Display(Name = "Ghi chú cho shop")]
    public string? GhiChu { get; set; }

    [Range(typeof(bool), "true", "true", ErrorMessage = "Vui lòng xác nhận bạn đã đủ 18 tuổi")]
    public bool XacNhanDuTuoi { get; set; }

    /// <summary>JSON [{ "id": 1, "soLuong": 2 }, ...] do JS điền từ giỏ hàng.</summary>
    public string? GioHangJson { get; set; }

    /// <summary>Ô ẩn chống bot: người thật không nhìn thấy nên luôn để trống.</summary>
    public string? TrangWeb { get; set; }
}

/// <summary>Trang "Đặt hàng thành công".</summary>
public class DatHangThanhCongViewModel
{
    public DonHang DonHang { get; set; } = null!;
}
