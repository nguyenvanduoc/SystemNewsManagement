using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Core.Interfaces;

/// <summary>
/// Điểm gắn thông báo cho khách khi đơn hàng thay đổi (Zalo ZNS, SMS, email...).
/// Được gọi khi khách đặt đơn thành công và mỗi lần quản trị viên đổi trạng thái đơn.
/// Bản hiện tại chỉ ghi log; muốn gửi Zalo thì viết thêm một lớp cài đặt interface này và đăng ký trong Program.cs.
/// Lỗi gửi thông báo KHÔNG được làm hỏng việc đặt đơn / đổi trạng thái.
/// </summary>
public interface IThongBaoDonHangService
{
    Task DonMoiAsync(DonHang donHang);
    Task DoiTrangThaiAsync(DonHang donHang, string trangThaiCu);
}
