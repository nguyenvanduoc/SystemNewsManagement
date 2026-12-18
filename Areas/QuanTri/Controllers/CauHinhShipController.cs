using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ThaiBeer.Areas.QuanTri.Filters;
using ThaiBeer.Areas.QuanTri.ViewModels;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Core.Interfaces;
using ThaiBeer.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Infrastructure.Services;

namespace ThaiBeer.Areas.QuanTri.Controllers;

/// <summary>
/// Cấu hình phí ship theo giá trị đơn (vd từ 500k miễn phí) và link gian hàng Shopee / TikTok Shop.
/// Chỉ Quản trị viên được sửa.
/// </summary>
[Authorize(Roles = VaiTroNguoiDung.QuanTriVien)]
[Area("QuanTri")]
[Route("quan-tri/cau-hinh-ship")]
[DinhDangVietNam]
public class CauHinhShipController : Controller
{
    private const int SoMucToiDa = 20;

    private readonly ThaiBeerDbContext _context;
    private readonly CuaHangService _cuaHang;
    private readonly ICacheInvalidatorService _cacheInvalidator;

    public CauHinhShipController(ThaiBeerDbContext context, CuaHangService cuaHang, ICacheInvalidatorService cacheInvalidator)
    {
        _context = context;
        _cuaHang = cuaHang;
        _cacheInvalidator = cacheInvalidator;
    }

    /// <summary>GET /quan-tri/cau-hinh-ship — bảng các mức phí ship (cả mức đang tắt) + link gian hàng.</summary>
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var muc = await _context.MucPhiShips.AsNoTracking().OrderBy(m => m.DonToiThieu).ToListAsync();
        var link = await _cuaHang.LayLinkGianHangAsync();

        return View(new CauHinhShipViewModel
        {
            Muc = muc.Select(m => new MucPhiShipNhap
            {
                DonToiThieu = DinhDangTien.So(m.DonToiThieu),
                PhiShip = DinhDangTien.So(m.PhiShip),
                TrangThaiHoatDong = m.TrangThaiHoatDong
            }).ToList(),
            LinkShopee = link.Shopee,
            LinkTikTok = link.TikTok
        });
    }

    /// <summary>
    /// POST /quan-tri/cau-hinh-ship — lưu đè toàn bộ. Bỏ qua dòng để trống; 2 mức trùng ngưỡng thì báo lỗi.
    /// Link sàn phải là http(s).
    /// </summary>
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CauHinhShipViewModel vm)
    {
        var mucHopLe = new List<MucPhiShip>();
        foreach (var m in vm.Muc ?? new())
        {
            if (string.IsNullOrWhiteSpace(m.DonToiThieu) && string.IsNullOrWhiteSpace(m.PhiShip)) continue; // dòng trống
            var nguong = DocTien.Doc(m.DonToiThieu);
            var phi = DocTien.Doc(m.PhiShip);
            if (nguong == null || phi == null)
            {
                ModelState.AddModelError(string.Empty, "Mỗi mức cần nhập đủ cả \"Đơn từ\" và \"Phí ship\" bằng chữ số, tối đa 12 chữ số (nhập 0 nếu miễn phí).");
                break;
            }
            mucHopLe.Add(new MucPhiShip { DonToiThieu = nguong.Value, PhiShip = phi.Value, TrangThaiHoatDong = m.TrangThaiHoatDong });
        }

        if (mucHopLe.Count > SoMucToiDa)
            ModelState.AddModelError(string.Empty, $"Tối đa {SoMucToiDa} mức phí ship.");

        var trung = mucHopLe.GroupBy(m => m.DonToiThieu).FirstOrDefault(g => g.Count() > 1);
        if (trung != null)
            ModelState.AddModelError(string.Empty, $"Có 2 mức cùng ngưỡng {DinhDangTien.Vnd(trung.Key)}. Mỗi ngưỡng chỉ được 1 mức.");

        if (mucHopLe.Any(m => m.TrangThaiHoatDong) && !mucHopLe.Any(m => m.TrangThaiHoatDong && m.DonToiThieu == 0))
            ModelState.AddModelError(string.Empty, "Cần có một mức bắt đầu \"Đơn từ 0\" để đơn nhỏ cũng tính được phí ship.");

        if (!LinkHopLe(vm.LinkShopee))
            ModelState.AddModelError(nameof(vm.LinkShopee), "Link Shopee phải bắt đầu bằng https://");
        if (!LinkHopLe(vm.LinkTikTok))
            ModelState.AddModelError(nameof(vm.LinkTikTok), "Link TikTok Shop phải bắt đầu bằng https://");

        if (!ModelState.IsValid)
            return View(vm);

        await _cuaHang.LuuCauHinhAsync(mucHopLe.OrderBy(m => m.DonToiThieu), vm.LinkShopee, vm.LinkTikTok);
        // Trang sản phẩm hiển thị ngưỡng miễn phí ship và nút sàn: xóa cache trang
        await _cacheInvalidator.LamMoiToanBoAsync();

        TempData["ThongBaoThanhCong"] = "Đã lưu cấu hình phí ship và link gian hàng.";
        return RedirectToAction(nameof(Index));
    }

    private static bool LinkHopLe(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp));
}
