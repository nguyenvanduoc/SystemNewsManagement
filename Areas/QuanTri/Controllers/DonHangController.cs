using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Areas.QuanTri.Filters;
using ThaiBeer.Areas.QuanTri.ViewModels;
using ThaiBeer.Core.Common;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Core.Interfaces;
using ThaiBeer.Infrastructure.Data;
using ThaiBeer.Infrastructure.Services;

namespace ThaiBeer.Areas.QuanTri.Controllers;

/// <summary>
/// Quản lý đơn hàng: danh sách theo trạng thái, xem chi tiết, báo giá (nhập giá cho sản phẩm 0đ),
/// đổi trạng thái (có ghi lịch sử) và in phiếu giao hàng.
/// Cả Quản trị viên và Biên tập viên đều được xử lý đơn.
/// </summary>
[Authorize]
[Area("QuanTri")]
[Route("quan-tri/don-hang")]
[DinhDangVietNam]
public class DonHangController : Controller
{
    private const int SoDongMoiTrang = 20;

    private readonly ThaiBeerDbContext _context;
    private readonly DonHangService _donHang;
    private readonly IThongBaoDonHangService _thongBao;
    private readonly ILogger<DonHangController> _logger;

    public DonHangController(ThaiBeerDbContext context, DonHangService donHang, IThongBaoDonHangService thongBao, ILogger<DonHangController> logger)
    {
        _context = context;
        _donHang = donHang;
        _thongBao = thongBao;
        _logger = logger;
    }

    /// <summary>GET /quan-tri/don-hang?trangThai=&amp;tuKhoa=&amp;tuNgay=&amp;denNgay=&amp;trang= — danh sách đơn, mới nhất trước.</summary>
    [HttpGet("")]
    public async Task<IActionResult> Index(string? trangThai, string? tuKhoa, DateTime? tuNgay, DateTime? denNgay, int trang = 1)
    {
        if (!TrangThaiDonHang.HopLe(trangThai)) trangThai = null;
        tuKhoa = string.IsNullOrWhiteSpace(tuKhoa) ? null : tuKhoa.Trim();

        // Lọc chung (ngày theo giờ Việt Nam + từ khóa) — dùng cho cả số đếm trên tab
        var loc = _context.DonHangs.AsNoTracking().AsQueryable();
        if (tuNgay.HasValue)
        {
            var tu = tuNgay.Value.Date.AddHours(-7);
            loc = loc.Where(d => d.NgayTao >= tu);
        }
        if (denNgay.HasValue)
        {
            var den = denNgay.Value.Date.AddDays(1).AddHours(-7);
            loc = loc.Where(d => d.NgayTao < den);
        }
        if (tuKhoa != null)
        {
            var soDt = new string(tuKhoa.Where(char.IsDigit).ToArray());
            loc = loc.Where(d => d.MaDonHang.Contains(tuKhoa) || d.HoTen.Contains(tuKhoa)
                                 || (soDt.Length >= 3 && d.SoDienThoai.Contains(soDt)));
        }

        var dem = await loc.GroupBy(d => d.TrangThai).Select(g => new { g.Key, SoLuong = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.SoLuong);

        var query = trangThai == null ? loc : loc.Where(d => d.TrangThai == trangThai);
        var tongKetQua = await query.CountAsync();
        var tongSoTrang = Math.Max(1, (int)Math.Ceiling(tongKetQua / (double)SoDongMoiTrang));
        trang = Math.Clamp(trang, 1, tongSoTrang);

        var donHangs = await query
            .Include(d => d.ChiTiets)
            .OrderByDescending(d => d.Id)
            .Skip((trang - 1) * SoDongMoiTrang)
            .Take(SoDongMoiTrang)
            .ToListAsync();

        return View(new DonHangDanhSachViewModel
        {
            DonHangs = donHangs,
            DemTheoTrangThai = dem,
            TongTatCa = dem.Values.Sum(),
            TrangThai = trangThai,
            TuKhoa = tuKhoa,
            TuNgay = tuNgay,
            DenNgay = denNgay,
            Trang = trang,
            TongSoTrang = tongSoTrang,
            TongKetQua = tongKetQua
        });
    }

    /// <summary>GET /quan-tri/don-hang/{id} — chi tiết đơn: khách, sản phẩm, báo giá, đổi trạng thái, lịch sử.</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> ChiTiet(int id)
    {
        var don = await LayDonAsync(id, tracking: false);
        return don == null ? NotFound() : View(don);
    }

    /// <summary>
    /// POST /quan-tri/don-hang/{id}/cap-nhat — lưu đơn giá từng dòng, phí ship (trống = tự tính), ghi chú nội bộ.
    /// Tiền được tính lại ở server. Chọn "Lưu báo giá &amp; xác nhận" thì đơn chuyển sang Đã xác nhận.
    /// </summary>
    [HttpPost("{id:int}/cap-nhat")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CapNhat(int id, DonHangCapNhatGiaViewModel vm)
    {
        var don = await LayDonAsync(id, tracking: true);
        if (don == null) return NotFound();

        var daKetThuc = don.TrangThai is TrangThaiDonHang.HoanThanh or TrangThaiDonHang.DaHuy;
        var nguoi = TenNguoiDung();
        var trangThaiCu = don.TrangThai;

        if (!daKetThuc)
        {
            foreach (var nhap in vm.Dong)
            {
                var dong = don.ChiTiets.FirstOrDefault(c => c.Id == nhap.Id);
                if (dong != null) dong.DonGia = DocTien.Doc(nhap.DonGia) ?? 0;
            }
            await _donHang.TinhLaiTienAsync(don, DocTien.Doc(vm.PhiShip));
        }

        don.GhiChuNoiBo = string.IsNullOrWhiteSpace(vm.GhiChuNoiBo) ? null : vm.GhiChuNoiBo.Trim();
        don.NgayCapNhat = DateTime.UtcNow;

        var conChoBaoGia = don.ChiTiets.Any(c => c.DonGia <= 0);
        if (!daKetThuc)
        {
            // Đã nhập đủ giá mà đơn đang "Chờ báo giá": chuyển sang Mới (hoặc Đã xác nhận nếu bấm nút xác nhận)
            if (vm.XacNhanLuon && !conChoBaoGia && trangThaiCu is TrangThaiDonHang.Moi or TrangThaiDonHang.ChoBaoGia)
                don.TrangThai = TrangThaiDonHang.DaXacNhan;
            else if (!conChoBaoGia && trangThaiCu == TrangThaiDonHang.ChoBaoGia)
                don.TrangThai = TrangThaiDonHang.Moi;
            else if (conChoBaoGia && trangThaiCu == TrangThaiDonHang.Moi)
                don.TrangThai = TrangThaiDonHang.ChoBaoGia;
        }

        don.LichSus.Add(new LichSuDonHang
        {
            TrangThaiCu = trangThaiCu,
            TrangThaiMoi = don.TrangThai,
            GhiChu = daKetThuc
                ? "Cập nhật ghi chú nội bộ"
                : $"Cập nhật giá: tạm tính {DinhDangTien.Vnd(don.TamTinh)}, phí ship {(don.PhiShip.HasValue ? DinhDangTien.Vnd(don.PhiShip.Value) : "chưa có")}",
            NguoiThucHien = nguoi,
            ThoiDiem = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        await ThongBaoNeuDoiTrangThaiAsync(don, trangThaiCu);

        if (vm.XacNhanLuon && conChoBaoGia && !daKetThuc)
            TempData["ThongBaoLoi"] = "Đã lưu, nhưng còn sản phẩm chưa có giá nên đơn chưa được xác nhận.";
        else
            TempData["ThongBaoThanhCong"] = daKetThuc ? "Đã lưu ghi chú nội bộ." : "Đã lưu báo giá của đơn " + don.MaDonHang + ".";

        return Redirect($"/quan-tri/don-hang/{id}");
    }

    /// <summary>POST /quan-tri/don-hang/{id}/doi-trang-thai — chuyển trạng thái đơn (ghi lịch sử, gọi thông báo cho khách).</summary>
    [HttpPost("{id:int}/doi-trang-thai")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiTrangThai(int id, string? trangThaiMoi, string? trangThaiKhac, string? ghiChu)
    {
        // Nút chính gửi trangThaiMoi; ô chọn "Chuyển sang trạng thái khác" gửi trangThaiKhac
        trangThaiMoi = string.IsNullOrEmpty(trangThaiMoi) ? trangThaiKhac : trangThaiMoi;

        var don = await LayDonAsync(id, tracking: true);
        if (don == null) return NotFound();

        if (trangThaiMoi == null || !TrangThaiDonHang.HopLe(trangThaiMoi) || trangThaiMoi == don.TrangThai)
        {
            TempData["ThongBaoLoi"] = "Trạng thái không hợp lệ.";
            return Redirect($"/quan-tri/don-hang/{id}");
        }

        // Chưa báo giá xong thì không cho xác nhận / giao / hoàn thành
        var canDuGia = trangThaiMoi is TrangThaiDonHang.DaXacNhan or TrangThaiDonHang.DangGiao or TrangThaiDonHang.HoanThanh;
        if (canDuGia && (don.ChiTiets.Any(c => c.DonGia <= 0) || !don.PhiShip.HasValue))
        {
            TempData["ThongBaoLoi"] = "Đơn còn sản phẩm chưa có giá hoặc chưa có phí ship. Hãy nhập giá ở khung Báo giá trước.";
            return Redirect($"/quan-tri/don-hang/{id}");
        }

        var trangThaiCu = don.TrangThai;
        don.TrangThai = trangThaiMoi;
        don.NgayCapNhat = DateTime.UtcNow;
        don.LichSus.Add(new LichSuDonHang
        {
            TrangThaiCu = trangThaiCu,
            TrangThaiMoi = trangThaiMoi,
            GhiChu = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim()[..Math.Min(500, ghiChu.Trim().Length)],
            NguoiThucHien = TenNguoiDung(),
            ThoiDiem = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        await ThongBaoNeuDoiTrangThaiAsync(don, trangThaiCu);

        TempData["ThongBaoThanhCong"] = $"Đơn {don.MaDonHang}: {TrangThaiDonHang.Ten(trangThaiCu)} → {TrangThaiDonHang.Ten(trangThaiMoi)}.";
        return Redirect($"/quan-tri/don-hang/{id}");
    }

    /// <summary>GET /quan-tri/don-hang/{id}/in — phiếu giao hàng khổ A5 để in.</summary>
    [HttpGet("{id:int}/in")]
    public async Task<IActionResult> In(int id)
    {
        var don = await LayDonAsync(id, tracking: false);
        return don == null ? NotFound() : View(don);
    }

    private async Task<DonHang?> LayDonAsync(int id, bool tracking)
    {
        var q = _context.DonHangs.Include(d => d.ChiTiets).Include(d => d.LichSus).AsQueryable();
        if (!tracking) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(d => d.Id == id);
    }

    private async Task ThongBaoNeuDoiTrangThaiAsync(DonHang don, string trangThaiCu)
    {
        if (don.TrangThai == trangThaiCu) return;
        try { await _thongBao.DoiTrangThaiAsync(don, trangThaiCu); }
        catch (Exception ex) { _logger.LogError(ex, "Gửi thông báo đổi trạng thái đơn {MaDonHang} thất bại.", don.MaDonHang); }
    }

    private string TenNguoiDung() =>
        User.FindFirstValue("HoTen") ?? User.Identity?.Name ?? "Quản trị";
}
