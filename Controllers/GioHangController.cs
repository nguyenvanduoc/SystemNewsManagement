using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Interfaces;
using ThaiBeer.Infrastructure.Data;
using ThaiBeer.Infrastructure.Services;
using ThaiBeer.Infrastructure.Web;
using ThaiBeer.ViewModels;

namespace ThaiBeer.Controllers;

/// <summary>
/// Giỏ hàng & đặt hàng phía khách. Giỏ hàng lưu trong localStorage của trình duyệt (để các trang vẫn được
/// cache dùng chung), server chỉ nhận danh sách { id, soLuong } và luôn tính lại giá từ database.
/// Các trang ở đây KHÔNG được cache (OutputCache NoStore) vì nội dung khác nhau cho từng khách.
/// </summary>
public class GioHangController : Controller
{
    public const string ChinhSachTinhTien = "GioHangTinhTien";
    public const string ChinhSachDatHang = "GioHangDatHang";
    private const string KhoaDonVuaDat = "DonVuaDat";

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    private readonly DonHangService _donHang;
    private readonly ThaiBeerDbContext _context;
    private readonly IThongBaoDonHangService _thongBao;
    private readonly ILogger<GioHangController> _logger;

    public GioHangController(DonHangService donHang, ThaiBeerDbContext context, IThongBaoDonHangService thongBao, ILogger<GioHangController> logger)
    {
        _donHang = donHang;
        _context = context;
        _thongBao = thongBao;
        _logger = logger;
    }

    /// <summary>GET /gio-hang — khung trang giỏ hàng; nội dung do /js/gio-hang.js vẽ sau khi gọi API tính tiền.</summary>
    [HttpGet("gio-hang")]
    [OutputCache(NoStore = true)]
    public IActionResult Index() => View();

    /// <summary>
    /// POST /api/gio-hang/tinh-tien — body: [{ "id": 1, "soLuong": 2 }].
    /// Trả về từng dòng với tên / ảnh / giá thật, tạm tính, phí ship, tổng tiền và gợi ý "mua thêm để được miễn phí ship".
    /// </summary>
    [HttpPost("api/gio-hang/tinh-tien")]
    [IgnoreAntiforgeryToken]
    [GioiHanDungLuong(32 * 1024)] // giỏ tối đa 50 dòng chỉ vài KB: chặn gửi dữ liệu khổng lồ làm nặng máy chủ
    [EnableRateLimiting(ChinhSachTinhTien)]
    public async Task<IActionResult> TinhTien([FromBody] List<DongGioHangYeuCau>? dong)
    {
        var ketQua = await _donHang.TinhGioHangAsync(dong);
        return Json(ketQua, _json);
    }

    /// <summary>GET /dat-hang — form thông tin người nhận + tóm tắt đơn.</summary>
    [HttpGet("dat-hang")]
    [OutputCache(NoStore = true)]
    public IActionResult DatHang() => View(new DatHangViewModel());

    /// <summary>
    /// POST /dat-hang — tạo đơn. Có chống giả mạo form (antiforgery), giới hạn 10 lần gửi / 10 phút mỗi IP
    /// và ô ẩn chống bot. Giá và phí ship được tính lại hoàn toàn ở server.
    /// </summary>
    [HttpPost("dat-hang")]
    [ValidateAntiForgeryToken]
    [GioiHanDungLuong(64 * 1024)]
    [EnableRateLimiting(ChinhSachDatHang)]
    [OutputCache(NoStore = true)]
    public async Task<IActionResult> DatHang(DatHangViewModel vm)
    {
        // Bot điền ô ẩn: giả vờ thành công, không lưu gì
        if (!string.IsNullOrEmpty(vm.TrangWeb))
            return Redirect("/gio-hang");

        var yeuCau = DocGioHang(vm.GioHangJson);
        var gio = await _donHang.TinhGioHangAsync(yeuCau);
        if (gio.Dong.Count == 0)
            ModelState.AddModelError(string.Empty, "Giỏ hàng đang trống hoặc các sản phẩm đã ngừng bán. Vui lòng chọn lại sản phẩm.");

        if (!ModelState.IsValid)
            return View(vm);

        var nguoiNhan = new ThongTinNguoiNhan(vm.HoTen, ChuanHoaSoDienThoai(vm.SoDienThoai), vm.Email, vm.DiaChi, vm.GhiChu);
        var don = await _donHang.TaoDonHangAsync(gio, nguoiNhan, HttpContext.Connection.RemoteIpAddress?.ToString());

        _logger.LogInformation("Đơn hàng mới {MaDonHang} ({TrangThai}).", don.MaDonHang, don.TrangThai);
        try { await _thongBao.DonMoiAsync(don); }
        catch (Exception ex) { _logger.LogError(ex, "Gửi thông báo đơn mới {MaDonHang} thất bại.", don.MaDonHang); }

        // Chỉ trình duyệt vừa đặt mới xem được trang thành công của đơn này
        TempData[KhoaDonVuaDat] = don.MaDonHang;
        return Redirect($"/dat-hang/thanh-cong/{don.MaDonHang}");
    }

    /// <summary>GET /dat-hang/thanh-cong/{maDon} — xác nhận đơn vừa đặt (và xóa giỏ hàng trên trình duyệt).</summary>
    [HttpGet("dat-hang/thanh-cong/{maDon}")]
    [OutputCache(NoStore = true)]
    public async Task<IActionResult> ThanhCong(string maDon)
    {
        if (!string.Equals(TempData.Peek(KhoaDonVuaDat) as string, maDon, StringComparison.Ordinal))
            return Redirect("/gio-hang");

        var don = await _context.DonHangs.AsNoTracking()
            .Include(d => d.ChiTiets)
            .FirstOrDefaultAsync(d => d.MaDonHang == maDon);
        if (don == null)
            return Redirect("/gio-hang");

        TempData.Keep(KhoaDonVuaDat); // tải lại trang vẫn xem được
        return View(new DatHangThanhCongViewModel { DonHang = don });
    }

    private static List<DongGioHangYeuCau> DocGioHang(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 20_000)
            return new();
        try
        {
            return JsonSerializer.Deserialize<List<DongGioHangYeuCau>>(json, _json) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    /// <summary>Bỏ khoảng trắng / dấu chấm / gạch, đổi +84 thành 0: "+84 912.345.678" → "0912345678".</summary>
    private static string ChuanHoaSoDienThoai(string sdt)
    {
        var so = new string(sdt.Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (so.StartsWith("+84")) so = "0" + so[3..];
        else if (so.StartsWith("84") && so.Length >= 11) so = "0" + so[2..];
        return so;
    }
}
