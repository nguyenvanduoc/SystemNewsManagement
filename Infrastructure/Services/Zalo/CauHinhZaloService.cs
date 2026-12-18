using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Infrastructure.Services.Zalo;

/// <summary>Cấu hình gửi Zalo ZNS tự động (lưu trong bảng CauHinhs, sửa tại /quan-tri/cau-hinh-zalo).</summary>
public class CauHinhZalo
{
    public bool BatTuDong { get; set; }
    public string? AppId { get; set; }
    public string? SecretKey { get; set; }
    public string? RefreshToken { get; set; }

    /// <summary>Các số Zalo của shop nhận báo đơn mới, cách nhau dấu phẩy.</summary>
    public string? SdtShop { get; set; }

    /// <summary>ID mẫu ZNS "đơn mới" gửi shop.</summary>
    public string? MauDonMoiShop { get; set; }

    /// <summary>ID mẫu ZNS "xác nhận đơn" gửi khách ngay khi đặt (không bắt buộc).</summary>
    public string? MauXacNhanKhach { get; set; }

    /// <summary>ID mẫu ZNS "đang giao" gửi khách khi shop chuyển đơn sang Đang giao.</summary>
    public string? MauDangGiaoKhach { get; set; }

    // Token do hệ thống tự quản lý
    public string? AccessToken { get; set; }
    public DateTime? AccessTokenHetHan { get; set; }
    public DateTime? LanLamMoiCuoi { get; set; }

    public bool DuThongTinKetNoi => !string.IsNullOrWhiteSpace(AppId) && !string.IsNullOrWhiteSpace(SecretKey) && !string.IsNullOrWhiteSpace(RefreshToken);

    public IReadOnlyList<string> DanhSachSdtShop =>
        SoZalo.TachDanhSach(SdtShop).Select(SoZalo.ChuanHoa).Where(s => s != null).Select(s => s!).Distinct().ToList();
}

/// <summary>Đọc / ghi cấu hình Zalo trong bảng CauHinhs (khóa "Zalo.*"), giữ trên RAM 5 phút.</summary>
public class CauHinhZaloService
{
    public const string TienTo = "Zalo.";
    private const string KhoaCache = "CauHinhZalo";

    private readonly ThaiBeerDbContext _context;
    private readonly IMemoryCache _cache;

    public CauHinhZaloService(ThaiBeerDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<CauHinhZalo> LayAsync(bool boQuaCache = false)
    {
        if (!boQuaCache && _cache.TryGetValue(KhoaCache, out CauHinhZalo? daLuu) && daLuu != null)
            return daLuu;

        var d = await _context.CauHinhs.AsNoTracking()
            .Where(c => c.Khoa.StartsWith(TienTo))
            .ToDictionaryAsync(c => c.Khoa[TienTo.Length..], c => c.GiaTri);

        string? Doc(string k) => d.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
        DateTime? DocNgay(string k) => DateTime.TryParse(Doc(k), null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t : null;

        var ch = new CauHinhZalo
        {
            BatTuDong = Doc(nameof(CauHinhZalo.BatTuDong)) == "1",
            AppId = Doc(nameof(CauHinhZalo.AppId)),
            SecretKey = Doc(nameof(CauHinhZalo.SecretKey)),
            RefreshToken = Doc(nameof(CauHinhZalo.RefreshToken)),
            SdtShop = Doc(nameof(CauHinhZalo.SdtShop)),
            MauDonMoiShop = Doc(nameof(CauHinhZalo.MauDonMoiShop)),
            MauXacNhanKhach = Doc(nameof(CauHinhZalo.MauXacNhanKhach)),
            MauDangGiaoKhach = Doc(nameof(CauHinhZalo.MauDangGiaoKhach)),
            AccessToken = Doc(nameof(CauHinhZalo.AccessToken)),
            AccessTokenHetHan = DocNgay(nameof(CauHinhZalo.AccessTokenHetHan)),
            LanLamMoiCuoi = DocNgay(nameof(CauHinhZalo.LanLamMoiCuoi))
        };
        _cache.Set(KhoaCache, ch, TimeSpan.FromMinutes(5));
        return ch;
    }

    /// <summary>Ghi các giá trị (khóa không có tiền tố "Zalo."). Giá trị null = xóa.</summary>
    public async Task GhiAsync(IDictionary<string, string?> giaTri)
    {
        foreach (var (k, v) in giaTri)
        {
            var khoa = TienTo + k;
            var dong = await _context.CauHinhs.FindAsync(khoa);
            if (dong == null) _context.CauHinhs.Add(new CauHinh { Khoa = khoa, GiaTri = v });
            else dong.GiaTri = v;
        }
        await _context.SaveChangesAsync();
        _cache.Remove(KhoaCache);
    }

    public void XoaCache() => _cache.Remove(KhoaCache);
}

/// <summary>Chuẩn hóa số điện thoại sang dạng Zalo yêu cầu: 0912345678 / +84 912... → 84912345678.</summary>
public static class SoZalo
{
    /// <summary>Tách danh sách số theo dấu phẩy / chấm phẩy / xuống dòng (KHÔNG tách theo dấu cách: "0965 156 658" là 1 số).</summary>
    public static IEnumerable<string> TachDanhSach(string? ds) =>
        (ds ?? "").Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0);

    public static string? ChuanHoa(string? sdt)
    {
        var so = new string((sdt ?? "").Where(char.IsDigit).ToArray());
        if (so.StartsWith("84") && so.Length >= 11) return so;
        if (so.StartsWith("0") && so.Length >= 10) return "84" + so[1..];
        return null;
    }
}
