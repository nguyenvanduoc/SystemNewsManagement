using System.Globalization;

namespace ThaiBeer.Core.Common;

/// <summary>Định dạng tiền Việt: 360000 → "360.000đ".</summary>
public static class DinhDangTien
{
    private static readonly CultureInfo _vi = CultureInfo.GetCultureInfo("vi-VN");

    public static string Vnd(decimal soTien) => So(soTien) + "đ";

    /// <summary>Số có dấu chấm ngăn cách hàng nghìn, không kèm "đ": 360000 → "360.000".</summary>
    public static string So(decimal soTien) => soTien.ToString("#,##0", _vi);

    /// <summary>Giá bán của sản phẩm: chưa có giá thì "Liên hệ".</summary>
    public static string GiaHienThi(decimal? giaBan) => giaBan is > 0 ? Vnd(giaBan.Value) : "Liên hệ";
}
