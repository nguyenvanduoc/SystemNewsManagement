using System.Text;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Infrastructure.Services;

/// <summary>Một mẫu tin nhắn gửi khách (shop sao chép rồi gửi qua Zalo).</summary>
public record MauTinNhan(string Ma, string Ten, string NoiDung);

/// <summary>
/// Soạn sẵn tin nhắn tư vấn gửi khách theo từng bước của đơn hàng: xác nhận đơn, báo giá, đang giao,
/// hoàn thành, hủy đơn. Dùng cho nút "Nhắn Zalo cho khách" trong trang Quản trị; sau này có thể dùng
/// lại nội dung khi gửi tự động bằng Zalo ZNS.
/// </summary>
public static class MauTinNhanDonHang
{
    public const string XacNhan = "xac-nhan";
    public const string BaoGia = "bao-gia";
    public const string DangGiao = "dang-giao";
    public const string HoanThanh = "hoan-thanh";
    public const string HuyDon = "huy-don";

    private const string ChuKy = "ThaiBeer · Hotline 0965 156 658";

    public static readonly IReadOnlyDictionary<string, string> TenMau = new Dictionary<string, string>
    {
        [XacNhan] = "Xác nhận đơn",
        [BaoGia] = "Báo giá",
        [DangGiao] = "Đang giao hàng",
        [HoanThanh] = "Cảm ơn sau khi nhận hàng",
        [HuyDon] = "Thông báo hủy đơn"
    };

    /// <summary>Mẫu phù hợp nhất với trạng thái hiện tại của đơn (được chọn sẵn trên giao diện).</summary>
    public static string MauGoiY(DonHang don) => don.TrangThai switch
    {
        TrangThaiDonHang.ChoBaoGia => BaoGia,
        TrangThaiDonHang.DangGiao => DangGiao,
        TrangThaiDonHang.HoanThanh => HoanThanh,
        TrangThaiDonHang.DaHuy => HuyDon,
        _ => XacNhan
    };

    public static IReadOnlyList<MauTinNhan> TaoTatCa(DonHang don) =>
        TenMau.Keys.Select(ma => new MauTinNhan(ma, TenMau[ma], Tao(don, ma))).ToList();

    public static string Tao(DonHang don, string ma)
    {
        var sb = new StringBuilder();
        var chao = $"ThaiBeer xin chào anh/chị {don.HoTen}!";
        var dongs = don.ChiTiets.OrderBy(c => c.Id).ToList();

        switch (ma)
        {
            case BaoGia:
                sb.AppendLine(chao);
                sb.AppendLine($"Shop gửi anh/chị báo giá đơn {don.MaDonHang}:");
                foreach (var d in dongs)
                    sb.AppendLine($"- {d.TenSanPham} ({d.QuyCach}): {d.SoLuong} x {GiaDong(d)}");
                AppendTien(sb, don);
                sb.AppendLine($"Giao đến: {don.DiaChi}");
                sb.AppendLine("Anh/chị nhắn \"Đồng ý\" để shop giao hàng, hoặc cần tư vấn thêm cứ nhắn shop nhé.");
                break;

            case DangGiao:
                sb.AppendLine(chao);
                sb.Append($"Đơn {don.MaDonHang} của anh/chị đã được giao cho đơn vị vận chuyển");
                sb.AppendLine(string.IsNullOrWhiteSpace(don.MaVanDon) ? "." : $", mã vận đơn: {don.MaVanDon}.");
                sb.AppendLine($"Số tiền thanh toán khi nhận hàng: {TongTien(don)}.");
                sb.AppendLine("Anh/chị để ý điện thoại giúp shop để nhận hàng nhé. Cảm ơn anh/chị!");
                break;

            case HoanThanh:
                sb.AppendLine(chao);
                sb.AppendLine($"Cảm ơn anh/chị đã nhận đơn {don.MaDonHang}. Chúc anh/chị có những buổi vui thật trọn vẹn cùng ThaiBeer!");
                sb.AppendLine("Bia ngon nhất khi uống lạnh 10-15°C. Nếu có góp ý về sản phẩm hay giao hàng, anh/chị nhắn shop nhé.");
                break;

            case HuyDon:
                sb.AppendLine(chao);
                sb.AppendLine($"Đơn {don.MaDonHang} đã được hủy theo trao đổi với anh/chị.");
                sb.AppendLine("Khi cần đặt lại, anh/chị cứ nhắn shop hoặc đặt trên website. Cảm ơn anh/chị đã quan tâm ThaiBeer!");
                break;

            default: // XacNhan
                sb.AppendLine(chao);
                sb.AppendLine($"Shop đã nhận đơn {don.MaDonHang}:");
                foreach (var d in dongs)
                    sb.AppendLine($"- {d.TenSanPham} x {d.SoLuong}");
                AppendTien(sb, don);
                sb.AppendLine($"Giao đến: {don.DiaChi}");
                sb.AppendLine("Anh/chị kiểm tra giúp shop thông tin đơn, shop sẽ giao sớm nhất ạ.");
                break;
        }

        sb.Append(ChuKy);
        return sb.ToString();
    }

    private static void AppendTien(StringBuilder sb, DonHang don)
    {
        if (don.PhiShip.HasValue)
            sb.AppendLine($"Phí giao hàng: {(don.PhiShip == 0 ? "Miễn phí" : DinhDangTien.Vnd(don.PhiShip.Value))}");
        sb.AppendLine($"Tổng thanh toán khi nhận hàng: {TongTien(don)}");
    }

    private static string GiaDong(ChiTietDonHang d) => d.DonGia > 0 ? DinhDangTien.Vnd(d.DonGia) : "[shop nhập giá]";

    private static string TongTien(DonHang don) =>
        don.TongTien.HasValue ? DinhDangTien.Vnd(don.TongTien.Value) : "[shop báo sau]";
}
