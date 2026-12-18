namespace ThaiBeer.Core.Common;

/// <summary>Một dòng giỏ hàng trình duyệt gửi lên: chỉ có mã sản phẩm và số lượng (giá luôn lấy lại từ database).</summary>
public class DongGioHangYeuCau
{
    public int Id { get; set; }
    public int SoLuong { get; set; }
}

/// <summary>Một dòng giỏ hàng sau khi server tính lại theo dữ liệu thật.</summary>
public class DongGioHang
{
    public int Id { get; set; }
    public string Ten { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    /// <summary>Ảnh gốc (lưu vào đơn hàng).</summary>
    public string? Anh { get; set; }
    /// <summary>Ảnh thu nhỏ 320px để hiển thị trong giỏ.</summary>
    public string? AnhNho { get; set; }
    public string? QuyCach { get; set; }
    /// <summary>0 = chưa có giá (chờ báo giá).</summary>
    public decimal DonGia { get; set; }
    public int SoLuong { get; set; }
    public decimal ThanhTien { get; set; }
    public bool ChoBaoGia => DonGia <= 0;
}

/// <summary>Kết quả tính giỏ hàng: dùng cho API /api/gio-hang/tinh-tien và trang đặt hàng.</summary>
public class KetQuaGioHang
{
    public List<DongGioHang> Dong { get; set; } = new();

    /// <summary>Mã các sản phẩm trình duyệt gửi lên nhưng không còn bán (đã ẩn / đã xóa): JS sẽ bỏ khỏi giỏ.</summary>
    public List<int> KhongConBan { get; set; } = new();

    public int TongSoLuong { get; set; }

    /// <summary>Tổng tiền các dòng đã có giá.</summary>
    public decimal TamTinh { get; set; }

    public bool CoSanPhamChoBaoGia { get; set; }

    /// <summary>NULL = chưa tính được (giỏ trống, có sản phẩm chờ báo giá, hoặc chưa cấu hình mức phí ship).</summary>
    public decimal? PhiShip { get; set; }

    /// <summary>NULL khi PhiShip chưa tính được.</summary>
    public decimal? TongTien { get; set; }

    /// <summary>Ngưỡng của mức phí ship tốt hơn kế tiếp (để hiện "Mua thêm X để ..."). NULL = đã ở mức tốt nhất.</summary>
    public decimal? NguongTiepTheo { get; set; }

    /// <summary>Phí ship khi đạt ngưỡng kế tiếp (0 = miễn phí).</summary>
    public decimal? PhiShipTiepTheo { get; set; }

    /// <summary>Ngưỡng thấp nhất được miễn phí ship (để vẽ thanh tiến độ). NULL = không có mức miễn phí.</summary>
    public decimal? NguongMienPhi { get; set; }
}
