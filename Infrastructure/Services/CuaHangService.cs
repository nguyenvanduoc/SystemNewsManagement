using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Infrastructure.Services;

/// <summary>Link gian hàng chung trên sàn TMĐT (dùng khi sản phẩm không có link riêng).</summary>
public record LinkGianHang(string? Shopee, string? TikTok);

/// <summary>
/// Cấu hình bán hàng: các mức phí ship và link gian hàng trên sàn.
/// Đọc rất thường xuyên (mỗi lần tính giỏ hàng) nên được giữ trong RAM, xóa cache mỗi khi quản trị viên lưu.
/// </summary>
public class CuaHangService
{
    public const string KhoaLinkShopee = "GianHang.Shopee";
    public const string KhoaLinkTikTok = "GianHang.TikTok";

    private const string CacheMucPhiShip = "CuaHang.MucPhiShip";
    private const string CacheLinkGianHang = "CuaHang.LinkGianHang";

    private readonly ThaiBeerDbContext _context;
    private readonly IMemoryCache _cache;

    public CuaHangService(ThaiBeerDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    /// <summary>Các mức phí ship ĐANG BẬT, sắp theo ngưỡng tăng dần.</summary>
    public async Task<IReadOnlyList<MucPhiShip>> LayMucPhiShipAsync()
    {
        if (_cache.TryGetValue(CacheMucPhiShip, out IReadOnlyList<MucPhiShip>? daLuu) && daLuu != null)
            return daLuu;

        var ds = await _context.MucPhiShips.AsNoTracking()
            .Where(m => m.TrangThaiHoatDong)
            .OrderBy(m => m.DonToiThieu)
            .ToListAsync();

        _cache.Set(CacheMucPhiShip, (IReadOnlyList<MucPhiShip>)ds, TimeSpan.FromMinutes(30));
        return ds;
    }

    public async Task<LinkGianHang> LayLinkGianHangAsync()
    {
        if (_cache.TryGetValue(CacheLinkGianHang, out LinkGianHang? daLuu) && daLuu != null)
            return daLuu;

        var cauHinh = await _context.CauHinhs.AsNoTracking()
            .Where(c => c.Khoa == KhoaLinkShopee || c.Khoa == KhoaLinkTikTok)
            .ToDictionaryAsync(c => c.Khoa, c => c.GiaTri);

        var link = new LinkGianHang(
            KhongRong(cauHinh.GetValueOrDefault(KhoaLinkShopee)),
            KhongRong(cauHinh.GetValueOrDefault(KhoaLinkTikTok)));

        _cache.Set(CacheLinkGianHang, link, TimeSpan.FromMinutes(30));
        return link;
    }

    /// <summary>Ghi đè toàn bộ mức phí ship và link gian hàng (trang /quan-tri/cau-hinh-ship).</summary>
    public async Task LuuCauHinhAsync(IEnumerable<MucPhiShip> mucMoi, string? linkShopee, string? linkTikTok)
    {
        _context.MucPhiShips.RemoveRange(await _context.MucPhiShips.ToListAsync());
        _context.MucPhiShips.AddRange(mucMoi.Select(m => new MucPhiShip
        {
            DonToiThieu = m.DonToiThieu,
            PhiShip = m.PhiShip,
            TrangThaiHoatDong = m.TrangThaiHoatDong
        }));

        await GhiCauHinhAsync(KhoaLinkShopee, KhongRong(linkShopee));
        await GhiCauHinhAsync(KhoaLinkTikTok, KhongRong(linkTikTok));
        await _context.SaveChangesAsync();

        _cache.Remove(CacheMucPhiShip);
        _cache.Remove(CacheLinkGianHang);
    }

    /// <summary>
    /// Phí ship cho một tạm tính: chọn mức có ngưỡng cao nhất mà tạm tính đạt tới.
    /// Trả về NULL khi không có mức nào áp dụng (chưa cấu hình, hoặc mức thấp nhất lớn hơn tạm tính).
    /// </summary>
    public static decimal? TinhPhiShip(decimal tamTinh, IReadOnlyList<MucPhiShip> mucDangBat)
    {
        var muc = mucDangBat.Where(m => tamTinh >= m.DonToiThieu).MaxBy(m => m.DonToiThieu);
        return muc?.PhiShip;
    }

    /// <summary>Mức kế tiếp có phí ship THẤP HƠN mức hiện tại (để khuyến khích mua thêm). NULL = đã tốt nhất.</summary>
    public static MucPhiShip? TimMucTotHon(decimal tamTinh, IReadOnlyList<MucPhiShip> mucDangBat)
    {
        var phiHienTai = TinhPhiShip(tamTinh, mucDangBat) ?? decimal.MaxValue;
        return mucDangBat
            .Where(m => m.DonToiThieu > tamTinh && m.PhiShip < phiHienTai)
            .OrderBy(m => m.DonToiThieu)
            .FirstOrDefault();
    }

    private async Task GhiCauHinhAsync(string khoa, string? giaTri)
    {
        var dong = await _context.CauHinhs.FindAsync(khoa);
        if (dong == null)
            _context.CauHinhs.Add(new CauHinh { Khoa = khoa, GiaTri = giaTri });
        else
            dong.GiaTri = giaTri;
    }

    private static string? KhongRong(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
