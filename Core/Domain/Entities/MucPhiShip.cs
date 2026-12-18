using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThaiBeer.Core.Domain.Entities;

/// <summary>
/// Một mức phí ship: "đơn có tạm tính từ DonToiThieu trở lên thì phí ship là PhiShip".
/// Hệ thống chọn mức đang bật có DonToiThieu cao nhất mà đơn đạt tới. PhiShip = 0 nghĩa là miễn phí.
/// </summary>
[Table("MucPhiShips")]
public class MucPhiShip
{
    public int Id { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal DonToiThieu { get; set; }

    [Column(TypeName = "decimal(18,0)")]
    public decimal PhiShip { get; set; }

    public bool TrangThaiHoatDong { get; set; } = true;
}

/// <summary>Cấu hình dạng khóa / giá trị của cửa hàng (vd link gian hàng Shopee, TikTok Shop).</summary>
[Table("CauHinhs")]
public class CauHinh
{
    [Key]
    [MaxLength(100)]
    [Column(TypeName = "varchar(100)")]
    public string Khoa { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? GiaTri { get; set; }
}
