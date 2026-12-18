using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Infrastructure.Services.Zalo;

/// <summary>
/// Tiến trình nền gửi các tin trong hàng đợi TinNhanZalos:
/// - Quét mỗi 15 giây (hoặc ngay khi có tin mới), mỗi lượt tối đa 20 tin đến hạn.
/// - Ngoài khung giờ gửi (mặc định 6h–22h giờ Việt Nam, Zalo không gửi tin chăm sóc khách ngoài khung này) → dời tới 6h sáng.
/// - Lỗi tạm thời (mạng, token, Zalo quá tải) → thử lại sau 1, 5, 30 phút; quá 4 lần hoặc lỗi vĩnh viễn → "Lỗi".
/// - Kết quả gửi tin của đơn hàng được ghi vào lịch sử đơn để shop thấy trong trang Quản trị.
/// </summary>
public class GuiZaloNenService : BackgroundService
{
    private const int SoLanThuToiDa = 4;
    private static readonly TimeSpan[] ThoiGianChoThuLai = { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30) };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TinHieuGuiZalo _tinHieu;
    private readonly ZaloZnsClient _zalo;
    private readonly ILogger<GuiZaloNenService> _logger;
    private readonly int _gioBatDau;
    private readonly int _gioKetThuc;

    public GuiZaloNenService(IServiceScopeFactory scopeFactory, TinHieuGuiZalo tinHieu, ZaloZnsClient zalo, IConfiguration config, ILogger<GuiZaloNenService> logger)
    {
        _scopeFactory = scopeFactory;
        _tinHieu = tinHieu;
        _zalo = zalo;
        _logger = logger;
        _gioBatDau = config.GetValue("Zalo:GioBatDau", 6);
        _gioKetThuc = config.GetValue("Zalo:GioKetThuc", 22);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); // chờ DbInitializer tạo bảng
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await XuLyMotLuotAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Zalo] Lỗi khi xử lý hàng đợi tin Zalo.");
            }

            try { await _tinHieu.ChoAsync(TimeSpan.FromSeconds(15), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>Gửi các tin đến hạn. Chỉ tiến trình này gửi (nút "Gửi lại" chỉ đặt lại hạn rồi đánh thức) nên không gửi trùng.</summary>
    private async Task XuLyMotLuotAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ThaiBeerDbContext>();

        // Quản trị viên TẮT gửi tự động: tin đang chờ giữ nguyên trong hàng đợi, không gửi cho tới khi bật lại
        var cauHinh = await scope.ServiceProvider.GetRequiredService<CauHinhZaloService>().LayAsync();
        if (!cauHinh.BatTuDong) return;

        var bayGio = DateTime.UtcNow;
        var tinDenHan = await db.TinNhanZalos
            .Where(t => t.TrangThai == TrangThaiTinZalo.ChoGui && t.GuiLuc <= bayGio)
            .OrderBy(t => t.GuiLuc).ThenBy(t => t.Id)
            .Take(20)
            .ToListAsync(ct);
        if (tinDenHan.Count == 0) return;

        var gioVn = bayGio.AddHours(7);
        if (!TrongKhungGio(gioVn.Hour))
        {
            var ganNhat = TinhLanGuiTiepTheo(bayGio);
            foreach (var t in tinDenHan) t.GuiLuc = ganNhat;
            await db.SaveChangesAsync(ct);
            _logger.LogInformation("[Zalo] Ngoài khung giờ gửi, dời {So} tin tới {Luc:HH:mm dd/MM} (giờ VN).", tinDenHan.Count, ganNhat.AddHours(7));
            return;
        }

        foreach (var tin in tinDenHan)
        {
            // "Nhận giữ" tin trong 2 phút bằng 1 lệnh UPDATE có điều kiện (nguyên tử): khi IIS recycle, tiến trình cũ và mới
            // chạy chồng nhau vài giây, hoặc có 2 bản website dùng chung database, thì chỉ 1 tiến trình gửi → khách không nhận tin trùng.
            var giuDen = DateTime.UtcNow.AddMinutes(2);
            var nhanDuoc = await db.TinNhanZalos
                .Where(t => t.Id == tin.Id && t.TrangThai == TrangThaiTinZalo.ChoGui && t.GuiLuc <= bayGio)
                .ExecuteUpdateAsync(u => u.SetProperty(t => t.GuiLuc, giuDen), ct);
            if (nhanDuoc == 0) continue; // tiến trình khác đã nhận tin này

            KetQuaGuiZns kq;
            try
            {
                var duLieu = JsonSerializer.Deserialize<Dictionary<string, string>>(tin.DuLieuJson) ?? new();
                kq = await _zalo.GuiAsync(tin.SoDienThoai, tin.TemplateId, duLieu, $"tb-{tin.Id}", ct);
            }
            catch (LoiKetNoiZalo ex)
            {
                kq = new KetQuaGuiZns(false, -1, ex.Message, null);
            }
            catch (HttpRequestException ex)
            {
                kq = new KetQuaGuiZns(false, -1, "Không kết nối được Zalo: " + ex.Message, null);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                kq = new KetQuaGuiZns(false, -1, "Zalo không phản hồi (quá thời gian chờ)", null);
            }

            tin.SoLanThu++;
            tin.KetQua = kq.ThongBao.Length > 500 ? kq.ThongBao[..500] : kq.ThongBao;

            if (kq.ThanhCong)
            {
                tin.TrangThai = TrangThaiTinZalo.DaGui;
                tin.MsgId = kq.MsgId;
                tin.DaGuiLuc = DateTime.UtcNow;
                await GhiLichSuAsync(db, tin, $"Zalo tự động: đã gửi \"{LoaiTinZalo.Ten(tin.Loai)}\" tới {HienSo(tin.SoDienThoai)}", ct);
            }
            else if (kq.LoiVinhVien || tin.SoLanThu >= SoLanThuToiDa)
            {
                tin.TrangThai = TrangThaiTinZalo.Loi;
                await GhiLichSuAsync(db, tin, $"Zalo tự động: gửi \"{LoaiTinZalo.Ten(tin.Loai)}\" tới {HienSo(tin.SoDienThoai)} thất bại ({kq.ThongBao})", ct);
                _logger.LogWarning("[Zalo] Tin {Id} thất bại hẳn: {Loi}", tin.Id, kq.ThongBao);
            }
            else
            {
                tin.GuiLuc = DateTime.UtcNow + ThoiGianChoThuLai[Math.Min(tin.SoLanThu - 1, ThoiGianChoThuLai.Length - 1)];
                _logger.LogWarning("[Zalo] Tin {Id} lỗi lần {Lan}, thử lại lúc {Luc:o}: {Loi}", tin.Id, tin.SoLanThu, tin.GuiLuc, kq.ThongBao);
            }
            await db.SaveChangesAsync(ct);
        }
    }

    private bool TrongKhungGio(int gio) => gio >= _gioBatDau && gio < _gioKetThuc;

    /// <summary>Thời điểm UTC gần nhất rơi vào đầu khung giờ gửi (giờ VN) + 5 phút.</summary>
    private DateTime TinhLanGuiTiepTheo(DateTime utc)
    {
        var vn = utc.AddHours(7);
        var moi = vn.Date.AddHours(_gioBatDau).AddMinutes(5);
        if (moi <= vn) moi = moi.AddDays(1);
        return moi.AddHours(-7);
    }

    private static async Task GhiLichSuAsync(ThaiBeerDbContext db, TinNhanZalo tin, string ghiChu, CancellationToken ct)
    {
        if (tin.DonHangId == null) return;
        var trangThai = await db.DonHangs.Where(d => d.Id == tin.DonHangId).Select(d => d.TrangThai).FirstOrDefaultAsync(ct);
        if (trangThai == null) return;
        db.LichSuDonHangs.Add(new LichSuDonHang
        {
            DonHangId = tin.DonHangId.Value,
            TrangThaiCu = trangThai,
            TrangThaiMoi = trangThai,
            GhiChu = ghiChu.Length > 500 ? ghiChu[..500] : ghiChu,
            NguoiThucHien = "Hệ thống",
            ThoiDiem = DateTime.UtcNow
        });
    }

    /// <summary>84912345678 → 0912 345 678 (dễ đọc trong lịch sử).</summary>
    private static string HienSo(string so84)
    {
        var s = so84.StartsWith("84") ? "0" + so84[2..] : so84;
        return s.Length == 10 ? $"{s[..4]} {s[4..7]} {s[7..]}" : s;
    }
}
