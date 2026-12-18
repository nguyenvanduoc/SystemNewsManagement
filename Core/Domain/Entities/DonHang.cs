using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ThaiBeer.Core.Domain.Common;

namespace ThaiBeer.Core.Domain.Entities;

/// <summary>Đơn hàng khách đặt (không cần tài khoản). Tiền lưu theo VNĐ, không có phần lẻ.</summary>
[Table("DonHangs")]
public class DonHang : BaseEntity
{
    /// <summary>Mã đơn hiển thị cho khách, dạng TB + yyMMdd (giờ VN) + số thứ tự trong ngày, vd TB2612180001.</summary>
    [Required]
    [MaxLength(20)]
    [Column(TypeName = "varchar(20)")]
    public string MaDonHang { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string HoTen { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    [Column(TypeName = "varchar(20)")]
    public string SoDienThoai { get; set; } = string.Empty;

    [MaxLength(150)]
    [Column(TypeName = "varchar(150)")]
    public string? Email { get; set; }

    [Required]
    [MaxLength(500)]
    public string DiaChi { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? GhiChu { get; set; }

    [Required]
    [MaxLength(20)]
    [Column(TypeName = "varchar(20)")]
    public string KenhBan { get; set; } = KenhBanHang.Website;

    [Required]
    [MaxLength(30)]
    [Column(TypeName = "varchar(30)")]
    public string TrangThai { get; set; } = TrangThaiDonHang.Moi;

    [Required]
    [MaxLength(20)]
    [Column(TypeName = "varchar(20)")]
    public string PhuongThucThanhToan { get; set; } = "COD";

    /// <summary>Tổng tiền hàng của các dòng đã có giá.</summary>
    [Column(TypeName = "decimal(18,0)")]
    public decimal TamTinh { get; set; }

    /// <summary>Phí ship. NULL = chưa xác định (đơn còn sản phẩm chờ báo giá).</summary>
    [Column(TypeName = "decimal(18,0)")]
    public decimal? PhiShip { get; set; }

    /// <summary>TamTinh + PhiShip. NULL khi đơn còn sản phẩm chờ báo giá.</summary>
    [Column(TypeName = "decimal(18,0)")]
    public decimal? TongTien { get; set; }

    [MaxLength(1000)]
    public string? GhiChuNoiBo { get; set; }

    /// <summary>Mã vận đơn của đơn vị giao hàng (GHN, GHTK, Viettel Post...), dùng trong tin nhắn "đang giao".</summary>
    [MaxLength(100)]
    public string? MaVanDon { get; set; }

    [MaxLength(45)]
    [Column(TypeName = "varchar(45)")]
    public string? DiaChiIp { get; set; }

    public virtual ICollection<ChiTietDonHang> ChiTiets { get; set; } = new List<ChiTietDonHang>();
    public virtual ICollection<LichSuDonHang> LichSus { get; set; } = new List<LichSuDonHang>();
}

/// <summary>
/// Một dòng sản phẩm trong đơn. Tên, ảnh, quy cách và đơn giá được CHỤP LẠI lúc đặt hàng,
/// nên sửa hoặc xóa sản phẩm sau này không làm sai đơn cũ.
/// </summary>
[Table("ChiTietDonHangs")]
public class ChiTietDonHang
{
    public int Id { get; set; }

    public int DonHangId { get; set; }

    /// <summary>NULL khi sản phẩm gốc đã bị xóa.</summary>
    public int? SanPhamId { get; set; }

    [Required]
    [MaxLength(250)]
    public string TenSanPham { get; set; } = string.Empty;

    [MaxLength(500)]
    [Column(TypeName = "varchar(500)")]
    public string? HinhAnh { get; set; }

    [MaxLength(150)]
    public string? QuyCach { get; set; }

    /// <summary>Đơn giá lúc đặt. 0 = sản phẩm chưa có giá, chờ quản trị viên báo giá.</summary>
    [Column(TypeName = "decimal(18,0)")]
    public decimal DonGia { get; set; }

    public int SoLuong { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal ThanhTien { get; set; }

    [ForeignKey(nameof(DonHangId))]
    public virtual DonHang? DonHang { get; set; }

    [ForeignKey(nameof(SanPhamId))]
    public virtual SanPham? SanPham { get; set; }
}

/// <summary>Nhật ký thay đổi trạng thái / báo giá của đơn: ai làm, lúc nào.</summary>
[Table("LichSuDonHangs")]
public class LichSuDonHang
{
    public int Id { get; set; }

    public int DonHangId { get; set; }

    [MaxLength(30)]
    [Column(TypeName = "varchar(30)")]
    public string? TrangThaiCu { get; set; }

    [Required]
    [MaxLength(30)]
    [Column(TypeName = "varchar(30)")]
    public string TrangThaiMoi { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? GhiChu { get; set; }

    [Required]
    [MaxLength(150)]
    public string NguoiThucHien { get; set; } = string.Empty;

    public DateTime ThoiDiem { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(DonHangId))]
    public virtual DonHang? DonHang { get; set; }
}
