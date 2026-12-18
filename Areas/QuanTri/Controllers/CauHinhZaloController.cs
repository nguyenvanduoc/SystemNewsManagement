using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Areas.QuanTri.Filters;
using ThaiBeer.Areas.QuanTri.ViewModels;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;
using ThaiBeer.Infrastructure.Data;
using ThaiBeer.Infrastructure.Services.Zalo;

namespace ThaiBeer.Areas.QuanTri.Controllers;

/// <summary>
/// Cấu hình gửi Zalo ZNS tự động: thông tin kết nối Zalo OA, số Zalo shop nhận đơn, ID các mẫu tin;
/// kiểm tra kết nối, gửi thử, xem nhật ký và gửi lại tin lỗi. Chỉ Quản trị viên.
/// </summary>
[Authorize(Roles = VaiTroNguoiDung.QuanTriVien)]
[Area("QuanTri")]
[Route("quan-tri/cau-hinh-zalo")]
[DinhDangVietNam]
public class CauHinhZaloController : Controller
{
    private readonly ThaiBeerDbContext _context;
    private readonly CauHinhZaloService _cauHinh;
    private readonly ZaloZnsClient _zalo;
    private readonly TinHieuGuiZalo _tinHieu;

    public CauHinhZaloController(ThaiBeerDbContext context, CauHinhZaloService cauHinh, ZaloZnsClient zalo, TinHieuGuiZalo tinHieu)
    {
        _context = context;
        _cauHinh = cauHinh;
        _zalo = zalo;
        _tinHieu = tinHieu;
    }

    /// <summary>GET /quan-tri/cau-hinh-zalo — form cấu hình + trạng thái token + 30 tin gần nhất.</summary>
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var ch = await _cauHinh.LayAsync(boQuaCache: true);
        return View(await TaoViewModelAsync(ch, new CauHinhZaloViewModel
        {
            BatTuDong = ch.BatTuDong,
            AppId = ch.AppId,
            SdtShop = ch.SdtShop,
            MauDonMoiShop = ch.MauDonMoiShop,
            MauXacNhanKhach = ch.MauXacNhanKhach,
            MauDangGiaoKhach = ch.MauDangGiaoKhach
        }));
    }

    /// <summary>
    /// POST /quan-tri/cau-hinh-zalo — lưu cấu hình. Ô Secret key / Refresh token để trống = giữ giá trị cũ
    /// (không bao giờ hiện lại 2 giá trị này trên trang). Nhập refresh token mới thì token cũ bị bỏ, lần gửi sau tự làm mới.
    /// </summary>
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CauHinhZaloViewModel vm)
    {
        var ch = await _cauHinh.LayAsync(boQuaCache: true);

        var sdtSai = SoZalo.TachDanhSach(vm.SdtShop).Where(s => SoZalo.ChuanHoa(s) == null).ToList();
        if (sdtSai.Count > 0)
            ModelState.AddModelError(nameof(vm.SdtShop), "Số không hợp lệ: " + string.Join(", ", sdtSai));

        if (vm.BatTuDong)
        {
            var coAppId = !string.IsNullOrWhiteSpace(vm.AppId);
            var coSecret = !string.IsNullOrWhiteSpace(vm.SecretKey) || !string.IsNullOrWhiteSpace(ch.SecretKey);
            var coRefresh = !string.IsNullOrWhiteSpace(vm.RefreshToken) || !string.IsNullOrWhiteSpace(ch.RefreshToken);
            if (!coAppId || !coSecret || !coRefresh)
                ModelState.AddModelError(string.Empty, "Muốn bật gửi tự động cần nhập đủ App ID, Secret key và Refresh token.");
            if (string.IsNullOrWhiteSpace(vm.MauDonMoiShop) && string.IsNullOrWhiteSpace(vm.MauXacNhanKhach) && string.IsNullOrWhiteSpace(vm.MauDangGiaoKhach))
                ModelState.AddModelError(string.Empty, "Cần nhập ít nhất một ID mẫu tin.");
            if (!string.IsNullOrWhiteSpace(vm.MauDonMoiShop) && string.IsNullOrWhiteSpace(vm.SdtShop))
                ModelState.AddModelError(nameof(vm.SdtShop), "Có mẫu \"đơn mới gửi shop\" thì cần nhập số Zalo của shop.");
        }

        if (!ModelState.IsValid)
        {
            // Không hiện lại Secret key / Refresh token vừa gõ (form lỗi thì phải nhập lại 2 ô này)
            ModelState.Remove(nameof(vm.SecretKey));
            ModelState.Remove(nameof(vm.RefreshToken));
            return View(await TaoViewModelAsync(ch, vm));
        }

        var giaTri = new Dictionary<string, string?>
        {
            [nameof(CauHinhZalo.BatTuDong)] = vm.BatTuDong ? "1" : "0",
            [nameof(CauHinhZalo.AppId)] = Gon(vm.AppId),
            [nameof(CauHinhZalo.SdtShop)] = Gon(vm.SdtShop),
            [nameof(CauHinhZalo.MauDonMoiShop)] = Gon(vm.MauDonMoiShop),
            [nameof(CauHinhZalo.MauXacNhanKhach)] = Gon(vm.MauXacNhanKhach),
            [nameof(CauHinhZalo.MauDangGiaoKhach)] = Gon(vm.MauDangGiaoKhach)
        };
        if (!string.IsNullOrWhiteSpace(vm.SecretKey))
            giaTri[nameof(CauHinhZalo.SecretKey)] = vm.SecretKey.Trim();
        if (!string.IsNullOrWhiteSpace(vm.RefreshToken))
        {
            giaTri[nameof(CauHinhZalo.RefreshToken)] = vm.RefreshToken.Trim();
            giaTri[nameof(CauHinhZalo.AccessToken)] = null;
            giaTri[nameof(CauHinhZalo.AccessTokenHetHan)] = null;
        }
        await _cauHinh.GhiAsync(giaTri);

        TempData["ThongBaoThanhCong"] = "Đã lưu cấu hình Zalo." + (vm.BatTuDong ? " Bấm \"Kiểm tra kết nối\" để thử lấy token." : " Gửi tự động đang TẮT.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /quan-tri/cau-hinh-zalo/kiem-tra — làm mới access token ngay để biết thông tin kết nối đúng chưa.</summary>
    [HttpPost("kiem-tra")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KiemTra()
    {
        try
        {
            await _zalo.LayAccessTokenAsync(batBuocLamMoi: true);
            TempData["ThongBaoThanhCong"] = "Kết nối Zalo thành công: đã lấy được access token mới.";
        }
        catch (LoiKetNoiZalo ex) { TempData["ThongBaoLoi"] = ex.Message; }
        catch (HttpRequestException ex) { TempData["ThongBaoLoi"] = "Không kết nối được Zalo: " + ex.Message; }
        catch (TaskCanceledException) { TempData["ThongBaoLoi"] = "Zalo không phản hồi (quá thời gian chờ)."; }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /quan-tri/cau-hinh-zalo/gui-thu — xếp 1 tin thử (dữ liệu mẫu) tới số chỉ định bằng mẫu đã chọn.</summary>
    [HttpPost("gui-thu")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuiThu(string? sdtThu, string? loaiMau)
    {
        var ch = await _cauHinh.LayAsync(boQuaCache: true);
        var sdt = SoZalo.ChuanHoa(sdtThu);
        var templateId = loaiMau switch
        {
            LoaiTinZalo.DonMoiShop => ch.MauDonMoiShop,
            LoaiTinZalo.XacNhanKhach => ch.MauXacNhanKhach,
            LoaiTinZalo.DangGiaoKhach => ch.MauDangGiaoKhach,
            _ => null
        };
        if (sdt == null) { TempData["ThongBaoLoi"] = "Số điện thoại gửi thử không hợp lệ."; return RedirectToAction(nameof(Index)); }
        if (string.IsNullOrWhiteSpace(templateId)) { TempData["ThongBaoLoi"] = "Mẫu này chưa có ID, hãy nhập và lưu trước."; return RedirectToAction(nameof(Index)); }

        var donMau = new DonHang
        {
            MaDonHang = "TB000000TEST", HoTen = "Khách Thử", SoDienThoai = "0900000000",
            DiaChi = "Địa chỉ thử", TongTien = 310000, MaVanDon = "GHN-THU123", NgayTao = DateTime.UtcNow,
            ChiTiets = { new ChiTietDonHang { Id = 1, TenSanPham = "Sản phẩm thử", SoLuong = 1 } }
        };
        var duLieu = loaiMau == LoaiTinZalo.DonMoiShop
            ? ThongBaoDonHangZaloService.DuLieuDonMoiShop(donMau)
            : ThongBaoDonHangZaloService.DuLieuKhach(donMau);

        _context.TinNhanZalos.Add(new TinNhanZalo
        {
            Loai = LoaiTinZalo.GuiThu,
            SoDienThoai = sdt,
            TemplateId = templateId.Trim(),
            DuLieuJson = JsonSerializer.Serialize(duLieu),
            GuiLuc = DateTime.UtcNow,
            NgayTao = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        _tinHieu.DanhThuc();

        TempData["ThongBaoThanhCong"] = "Đã xếp tin gửi thử. Tải lại trang sau vài giây để xem kết quả ở bảng Nhật ký.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<CauHinhZaloViewModel> TaoViewModelAsync(CauHinhZalo ch, CauHinhZaloViewModel vm)
    {
        vm.DangBatDaLuu = ch.BatTuDong;
        vm.DaCoSecretKey = !string.IsNullOrWhiteSpace(ch.SecretKey);
        vm.DaCoRefreshToken = !string.IsNullOrWhiteSpace(ch.RefreshToken);
        vm.AccessTokenHetHan = ch.AccessToken != null ? ch.AccessTokenHetHan : null;
        vm.LanLamMoiCuoi = ch.LanLamMoiCuoi;
        vm.TinGanDay = await _context.TinNhanZalos.AsNoTracking()
            .Include(t => t.DonHang)
            .OrderByDescending(t => t.Id)
            .Take(30)
            .ToListAsync();
        vm.SecretKey = null;
        vm.RefreshToken = null;
        return vm;
    }

    private static string? Gon(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
