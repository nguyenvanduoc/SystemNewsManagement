using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Core.Interfaces;

namespace ThaiBeer.Infrastructure.Services;

/// <summary>Bản mặc định của IThongBaoDonHangService: chưa gửi cho khách, chỉ ghi log để theo dõi.</summary>
public class ThongBaoDonHangGhiLogService : IThongBaoDonHangService
{
    private readonly ILogger<ThongBaoDonHangGhiLogService> _logger;

    public ThongBaoDonHangGhiLogService(ILogger<ThongBaoDonHangGhiLogService> logger)
    {
        _logger = logger;
    }

    public Task DonMoiAsync(DonHang donHang)
    {
        _logger.LogInformation("[Thông báo đơn] Đơn mới {MaDonHang} ({TrangThai}).",
            donHang.MaDonHang, TrangThaiDonHang.Ten(donHang.TrangThai));
        return Task.CompletedTask;
    }

    public Task DoiTrangThaiAsync(DonHang donHang, string trangThaiCu)
    {
        _logger.LogInformation("[Thông báo đơn] Đơn {MaDonHang}: {TrangThaiCu} → {TrangThaiMoi}.",
            donHang.MaDonHang, TrangThaiDonHang.Ten(trangThaiCu), TrangThaiDonHang.Ten(donHang.TrangThai));
        return Task.CompletedTask;
    }
}
