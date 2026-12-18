using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.ViewModels;

public class SanPhamChiTietViewModel
{
    public SanPham SanPham { get; set; } = null!;
    public IReadOnlyList<SanPham> SanPhamLienQuan { get; set; } = new List<SanPham>();

    /// <summary>Link Shopee để hiển thị: link riêng của sản phẩm, nếu trống thì link gian hàng chung. NULL = ẩn nút.</summary>
    public string? LinkShopee { get; set; }

    /// <summary>Link TikTok Shop để hiển thị (cùng quy tắc với LinkShopee).</summary>
    public string? LinkTikTok { get; set; }

    /// <summary>Ngưỡng đơn được miễn phí ship (để hiện dải thông báo). NULL = không có mức miễn phí.</summary>
    public decimal? NguongMienPhiShip { get; set; }
}
