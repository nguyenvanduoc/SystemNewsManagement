namespace ThaiBeer.Core.Domain.Common;

/// <summary>Các trạng thái của đơn hàng (lưu vào cột DonHangs.TrangThai).</summary>
public static class TrangThaiDonHang
{
    /// <summary>Đơn mới, mọi sản phẩm đều đã có giá.</summary>
    public const string Moi = "Moi";

    /// <summary>Đơn có sản phẩm chưa có giá (0đ): quản trị viên cần nhập giá rồi gọi xác nhận với khách.</summary>
    public const string ChoBaoGia = "ChoBaoGia";

    public const string DaXacNhan = "DaXacNhan";
    public const string DangGiao = "DangGiao";
    public const string HoanThanh = "HoanThanh";
    public const string DaHuy = "DaHuy";

    /// <summary>Thứ tự hiển thị trên các tab của trang Quản lý đơn hàng.</summary>
    public static readonly IReadOnlyList<string> TatCa = new[] { Moi, ChoBaoGia, DaXacNhan, DangGiao, HoanThanh, DaHuy };

    public static readonly IReadOnlyDictionary<string, string> TenHienThi = new Dictionary<string, string>
    {
        [Moi] = "Mới",
        [ChoBaoGia] = "Chờ báo giá",
        [DaXacNhan] = "Đã xác nhận",
        [DangGiao] = "Đang giao",
        [HoanThanh] = "Hoàn thành",
        [DaHuy] = "Đã hủy"
    };

    /// <summary>Đơn còn cần xử lý (dùng cho số đỏ trên menu Quản trị).</summary>
    public static readonly IReadOnlyList<string> CanXuLy = new[] { Moi, ChoBaoGia };

    public static bool HopLe(string? trangThai) => trangThai != null && TenHienThi.ContainsKey(trangThai);

    public static string Ten(string? trangThai) =>
        trangThai != null && TenHienThi.TryGetValue(trangThai, out var ten) ? ten : (trangThai ?? "");
}

/// <summary>Kênh phát sinh đơn hàng. Hiện chỉ có Website; Shopee / TikTok Shop để dành cho việc gộp đơn từ sàn sau này.</summary>
public static class KenhBanHang
{
    public const string Website = "Website";
    public const string Shopee = "Shopee";
    public const string TikTokShop = "TikTokShop";

    public static readonly IReadOnlyDictionary<string, string> TenHienThi = new Dictionary<string, string>
    {
        [Website] = "Website",
        [Shopee] = "Shopee",
        [TikTokShop] = "TikTok Shop"
    };

    public static string Ten(string? kenh) =>
        kenh != null && TenHienThi.TryGetValue(kenh, out var ten) ? ten : (kenh ?? "");
}
