using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Areas.QuanTri.BaoCao;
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

    /// <summary>
    /// GET /quan-tri/don-hang?trangThai=&amp;tuKhoa=&amp;ky=ngay|tuan|thang|nam|khoang&amp;ngay=&amp;thang=&amp;nam=&amp;tuNgay=&amp;denNgay=&amp;trang=
    /// — danh sách đơn, mới nhất trước, kèm số đếm theo trạng thái và tổng hợp nhanh của kỳ đang lọc.
    /// </summary>
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] BoLocDonHang boLoc)
    {
        boLoc.ChuanHoa();
        if (!TrangThaiDonHang.HopLe(boLoc.TrangThai)) boLoc.TrangThai = null;

        // Lọc chung (kỳ thời gian + từ khóa) — dùng cho số đếm trên tab
        var loc = ApDungBoLoc(_context.DonHangs.AsNoTracking(), boLoc, theoTrangThai: false);
        var dem = await loc.GroupBy(d => d.TrangThai).Select(g => new { g.Key, SoLuong = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.SoLuong);

        var query = boLoc.TrangThai == null ? loc : loc.Where(d => d.TrangThai == boLoc.TrangThai);
        var tongKetQua = await query.CountAsync();
        var tongSoTrang = Math.Max(1, (int)Math.Ceiling(tongKetQua / (double)SoDongMoiTrang));
        boLoc.Trang = Math.Clamp(boLoc.Trang, 1, tongSoTrang);

        var donHangs = await query
            .Include(d => d.ChiTiets)
            .OrderByDescending(d => d.Id)
            .Skip((boLoc.Trang - 1) * SoDongMoiTrang)
            .Take(SoDongMoiTrang)
            .ToListAsync();

        return View(new DonHangDanhSachViewModel
        {
            DonHangs = donHangs,
            BoLoc = boLoc,
            DemTheoTrangThai = dem,
            TongTatCa = dem.Values.Sum(),
            TongSoTrang = tongSoTrang,
            TongKetQua = tongKetQua,
            TongHop = await TinhTongHopAsync(query)
        });
    }

    /// <summary>
    /// GET /quan-tri/don-hang/xuat-excel?(cùng bộ lọc với danh sách) — báo cáo Excel (.xlsx) gồm 4 sheet:
    /// Tổng hợp (số liệu + thống kê theo ngày), Đơn hàng, Chi tiết sản phẩm, Theo sản phẩm.
    /// </summary>
    [HttpGet("xuat-excel")]
    public async Task<IActionResult> XuatExcel([FromQuery] BoLocDonHang boLoc, [FromServices] BaoCaoDonHangExcel baoCao)
    {
        boLoc.ChuanHoa();
        if (!TrangThaiDonHang.HopLe(boLoc.TrangThai)) boLoc.TrangThai = null;

        var query = ApDungBoLoc(_context.DonHangs.AsNoTracking(), boLoc, theoTrangThai: true);
        var soDon = await query.CountAsync();
        if (soDon > BaoCaoDonHangExcel.SoDonToiDa)
        {
            TempData["ThongBaoLoi"] = $"Kỳ đang chọn có {soDon:N0} đơn, vượt giới hạn {BaoCaoDonHangExcel.SoDonToiDa:N0} đơn mỗi file. Hãy chọn kỳ ngắn hơn.";
            return Redirect("/quan-tri/don-hang" + boLoc.Query());
        }

        var donHangs = await query.Include(d => d.ChiTiets).OrderBy(d => d.NgayTao).ThenBy(d => d.Id).ToListAsync();
        var noiDung = baoCao.Tao(donHangs, boLoc, TenNguoiDung());
        var (tu, den) = boLoc.KhoangNgay();
        var tenFile = "bao-cao-don-hang"
            + (tu.HasValue ? "-" + tu.Value.ToString("yyyyMMdd") : "")
            + (den.HasValue && den != tu ? "-" + den.Value.ToString("yyyyMMdd") : "")
            + (boLoc.TrangThai != null ? "-" + boLoc.TrangThai : "")
            + ".xlsx";
        _logger.LogInformation("{Nguoi} xuất Excel {SoDon} đơn ({Ky}).", TenNguoiDung(), donHangs.Count, boLoc.MoTaKy());
        return File(noiDung, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", tenFile);
    }

    /// <summary>Áp dụng kỳ thời gian (giờ VN → UTC), từ khóa (mã đơn / tên / SĐT) và (tùy chọn) trạng thái.</summary>
    private static IQueryable<DonHang> ApDungBoLoc(IQueryable<DonHang> q, BoLocDonHang boLoc, bool theoTrangThai)
    {
        var (tuUtc, denUtc) = boLoc.KhoangUtc();
        if (tuUtc.HasValue) q = q.Where(d => d.NgayTao >= tuUtc.Value);
        if (denUtc.HasValue) q = q.Where(d => d.NgayTao < denUtc.Value);
        if (boLoc.TuKhoa != null)
        {
            var tuKhoa = boLoc.TuKhoa;
            var soDt = new string(tuKhoa.Where(char.IsDigit).ToArray());
            q = q.Where(d => d.MaDonHang.Contains(tuKhoa) || d.HoTen.Contains(tuKhoa)
                             || (soDt.Length >= 3 && d.SoDienThoai.Contains(soDt)));
        }
        if (theoTrangThai && boLoc.TrangThai != null) q = q.Where(d => d.TrangThai == boLoc.TrangThai);
        return q;
    }

    private static async Task<TongHopDonHang> TinhTongHopAsync(IQueryable<DonHang> q)
    {
        var nhom = await q.GroupBy(d => d.TrangThai)
            .Select(g => new { TrangThai = g.Key, SoDon = g.Count(), Tong = g.Sum(d => d.TongTien ?? 0) })
            .ToListAsync();
        return new TongHopDonHang
        {
            SoDon = nhom.Sum(x => x.SoDon),
            TongGiaTri = nhom.Where(x => x.TrangThai != TrangThaiDonHang.DaHuy).Sum(x => x.Tong),
            DoanhThu = nhom.Where(x => x.TrangThai == TrangThaiDonHang.HoanThanh).Sum(x => x.Tong),
            SoDonHoanThanh = nhom.Where(x => x.TrangThai == TrangThaiDonHang.HoanThanh).Sum(x => x.SoDon),
            SoDonHuy = nhom.Where(x => x.TrangThai == TrangThaiDonHang.DaHuy).Sum(x => x.SoDon),
            SoDonChoBaoGia = nhom.Where(x => x.TrangThai == TrangThaiDonHang.ChoBaoGia).Sum(x => x.SoDon)
        };
    }

    /// <summary>GET /quan-tri/don-hang/{id} — chi tiết đơn: khách, sản phẩm, báo giá, đổi trạng thái, lịch sử.</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> ChiTiet(int id)
    {
        var don = await LayDonAsync(id, tracking: false);
        if (don == null) return NotFound();
        // Tin Zalo tự động của đơn (đã gửi / đang chờ / lỗi) để hiện trong khung "Nhắn Zalo"
        ViewBag.TinZalo = await _context.TinNhanZalos.AsNoTracking()
            .Where(t => t.DonHangId == id).OrderBy(t => t.Id).ToListAsync();
        return View(don);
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

        // Ô có chữ mà đọc không ra số hợp lệ (vd quá 12 chữ số): báo lỗi, không lưu gì
        var oSai = vm.Dong.Where(d => !string.IsNullOrWhiteSpace(d.DonGia) && DocTien.Doc(d.DonGia) == null).Select(d => d.DonGia!.Trim()).ToList();
        if (!string.IsNullOrWhiteSpace(vm.PhiShip) && DocTien.Doc(vm.PhiShip) == null) oSai.Add(vm.PhiShip.Trim());
        if (!daKetThuc && oSai.Count > 0)
        {
            TempData["ThongBaoLoi"] = $"Số tiền không hợp lệ: {string.Join(", ", oSai.Select(x => x.Length > 20 ? x[..20] + "…" : x))}. Chỉ nhập chữ số, tối đa 12 chữ số (999.999.999.999đ).";
            return Redirect($"/quan-tri/don-hang/{id}");
        }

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
    public async Task<IActionResult> DoiTrangThai(int id, string? trangThaiMoi, string? trangThaiKhac, string? ghiChu, string? maVanDon, bool chiLuuMaVanDon = false)
    {
        // Nút chính gửi trangThaiMoi; ô chọn "Chuyển sang trạng thái khác" gửi trangThaiKhac
        trangThaiMoi = string.IsNullOrEmpty(trangThaiMoi) ? trangThaiKhac : trangThaiMoi;

        var don = await LayDonAsync(id, tracking: true);
        if (don == null) return NotFound();

        maVanDon = string.IsNullOrWhiteSpace(maVanDon) ? null : maVanDon.Trim()[..Math.Min(100, maVanDon.Trim().Length)];
        var doiMaVanDon = maVanDon != don.MaVanDon;

        // Nút "Lưu mã vận đơn": chỉ cập nhật mã vận đơn, giữ nguyên trạng thái
        if (chiLuuMaVanDon)
        {
            if (doiMaVanDon)
            {
                don.MaVanDon = maVanDon;
                don.NgayCapNhat = DateTime.UtcNow;
                don.LichSus.Add(new LichSuDonHang
                {
                    TrangThaiCu = don.TrangThai,
                    TrangThaiMoi = don.TrangThai,
                    GhiChu = maVanDon == null ? "Xóa mã vận đơn" : $"Mã vận đơn: {maVanDon}",
                    NguoiThucHien = TenNguoiDung(),
                    ThoiDiem = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }
            TempData["ThongBaoThanhCong"] = "Đã lưu mã vận đơn.";
            return Redirect($"/quan-tri/don-hang/{id}");
        }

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
        if (doiMaVanDon) don.MaVanDon = maVanDon;

        var ghiChuLichSu = string.Join(" · ", new[]
        {
            doiMaVanDon && maVanDon != null ? $"Mã vận đơn: {maVanDon}" : null,
            string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim()
        }.Where(x => x != null));

        don.LichSus.Add(new LichSuDonHang
        {
            TrangThaiCu = trangThaiCu,
            TrangThaiMoi = trangThaiMoi,
            GhiChu = ghiChuLichSu.Length == 0 ? null : ghiChuLichSu[..Math.Min(500, ghiChuLichSu.Length)],
            NguoiThucHien = TenNguoiDung(),
            ThoiDiem = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        await ThongBaoNeuDoiTrangThaiAsync(don, trangThaiCu);

        TempData["ThongBaoThanhCong"] = $"Đơn {don.MaDonHang}: {TrangThaiDonHang.Ten(trangThaiCu)} → {TrangThaiDonHang.Ten(trangThaiMoi)}.";
        return Redirect($"/quan-tri/don-hang/{id}");
    }

    /// <summary>
    /// GET /quan-tri/don-hang/kiem-tra-don-moi?sauId=123 — trang Quản trị gọi khoảng 20 giây/lần để báo đơn mới cho shop
    /// (chuông, popup, thông báo trên máy). Trả về số đơn cần xử lý, Id đơn lớn nhất và tối đa 5 đơn có Id &gt; sauId.
    /// Không gửi sauId (lần đầu mở trên trình duyệt này) thì không trả danh sách đơn, chỉ trả Id lớn nhất để ghi nhớ.
    /// </summary>
    [HttpGet("kiem-tra-don-moi")]
    public async Task<IActionResult> KiemTraDonMoi(int? sauId)
    {
        Response.Headers.CacheControl = "no-store";
        var soCanXuLy = await _context.DonHangs.CountAsync(d => TrangThaiDonHang.CanXuLy.Contains(d.TrangThai));
        var idLonNhat = await _context.DonHangs.MaxAsync(d => (int?)d.Id) ?? 0;

        var donMoi = sauId == null ? new List<object>() : (await _context.DonHangs.AsNoTracking()
            .Where(d => d.Id > sauId.Value)
            .OrderByDescending(d => d.Id)
            .Take(5)
            .Select(d => new { d.Id, d.MaDonHang, d.HoTen, d.TongTien, d.TrangThai })
            .ToListAsync())
            .Select(d => (object)new
            {
                id = d.Id,
                maDon = d.MaDonHang,
                hoTen = d.HoTen,
                tongTien = d.TongTien.HasValue ? DinhDangTien.Vnd(d.TongTien.Value) : "Chờ báo giá",
                trangThai = TrangThaiDonHang.Ten(d.TrangThai)
            }).ToList();

        return Json(new { soCanXuLy, idLonNhat, donMoi });
    }

    /// <summary>
    /// POST /quan-tri/don-hang/{id}/ghi-nhan-zalo — ghi vào lịch sử đơn rằng shop đã nhắn Zalo cho khách (mẫu nào, ai nhắn).
    /// Gọi từ nút "Sao chép &amp; mở Zalo"; token chống giả mạo gửi trong header RequestVerificationToken.
    /// </summary>
    [HttpPost("{id:int}/ghi-nhan-zalo")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GhiNhanZalo(int id, string? mau)
    {
        var don = await _context.DonHangs.FirstOrDefaultAsync(d => d.Id == id);
        if (don == null) return NotFound();

        var tenMau = mau != null && MauTinNhanDonHang.TenMau.TryGetValue(mau, out var ten) ? ten : "Tin nhắn tự soạn";
        _context.LichSuDonHangs.Add(new LichSuDonHang
        {
            DonHangId = don.Id,
            TrangThaiCu = don.TrangThai,
            TrangThaiMoi = don.TrangThai,
            GhiChu = $"Đã nhắn Zalo cho khách: {tenMau}",
            NguoiThucHien = TenNguoiDung(),
            ThoiDiem = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        return Json(new { ok = true });
    }

    /// <summary>
    /// POST /quan-tri/don-hang/gui-lai-zalo/{tinId} — đưa tin Zalo tự động bị lỗi về hàng đợi để gửi lại ngay
    /// (nút "Gửi lại" ở trang chi tiết đơn và trang Cấu hình Zalo). Tiến trình nền gửi, nên không bao giờ gửi trùng.
    /// </summary>
    [HttpPost("gui-lai-zalo/{tinId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuiLaiZalo(int tinId, string? quayVe, [FromServices] ThaiBeer.Infrastructure.Services.Zalo.TinHieuGuiZalo tinHieu)
    {
        var tin = await _context.TinNhanZalos.FindAsync(tinId);
        if (tin != null && tin.TrangThai != TrangThaiTinZalo.DaGui)
        {
            tin.TrangThai = TrangThaiTinZalo.ChoGui;
            tin.SoLanThu = 0;
            tin.GuiLuc = DateTime.UtcNow;
            tin.KetQua = "Đang gửi lại…";
            await _context.SaveChangesAsync();
            tinHieu.DanhThuc();
            TempData["ThongBaoThanhCong"] = "Đã đưa tin Zalo vào hàng đợi gửi lại. Tải lại trang sau vài giây để xem kết quả.";
        }
        return Url.IsLocalUrl(quayVe) ? Redirect(quayVe) : Redirect("/quan-tri/don-hang");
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
