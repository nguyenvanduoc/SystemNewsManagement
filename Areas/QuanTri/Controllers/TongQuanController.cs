using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Areas.QuanTri.ViewModels;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Infrastructure.Data;

namespace ThaiBeer.Areas.QuanTri.Controllers;

[Authorize]
[Area("QuanTri")]
[Route("quan-tri")]
public class TongQuanController : Controller
{
    private readonly ThaiBeerDbContext _context;

    public TongQuanController(ThaiBeerDbContext context)
    {
        _context = context;
    }

    [HttpGet("")]
    [HttpGet("tong-quan")]
    public async Task<IActionResult> Index()
    {
        // Mốc thời gian theo giờ Việt Nam (UTC+7), lưu trong DB là UTC
        var gioVn = DateTime.UtcNow.AddHours(7);
        var dauNgayUtc = gioVn.Date.AddHours(-7);
        var dauThangUtc = new DateTime(gioVn.Year, gioVn.Month, 1).AddHours(-7);

        var vm = new TongQuanViewModel
        {
            DonCanXuLy = await _context.DonHangs.CountAsync(d => d.TrangThai == TrangThaiDonHang.Moi || d.TrangThai == TrangThaiDonHang.ChoBaoGia),
            DonChoBaoGia = await _context.DonHangs.CountAsync(d => d.TrangThai == TrangThaiDonHang.ChoBaoGia),
            DonHomNay = await _context.DonHangs.CountAsync(d => d.NgayTao >= dauNgayUtc),
            DoanhThuThang = await _context.DonHangs
                .Where(d => d.TrangThai == TrangThaiDonHang.HoanThanh && d.NgayTao >= dauThangUtc)
                .SumAsync(d => d.TongTien ?? 0),
            TongSanPham = await _context.SanPhams.CountAsync(),
            TongDanhMuc = await _context.DanhMucs.CountAsync(),
            TongBaiViet = await _context.BaiViets.CountAsync(),
            TongLienHeMoiChuaXuLy = await _context.LienHes.CountAsync(l => !l.DaXuLy),
            SanPhamMoi = await _context.SanPhams
                .Include(s => s.DanhMuc)
                .OrderByDescending(s => s.Id)
                .Take(5)
                .ToListAsync(),
            LienHeMoiNhat = await _context.LienHes
                .OrderByDescending(l => l.Id)
                .Take(5)
                .ToListAsync()
        };

        return View(vm);
    }
}
