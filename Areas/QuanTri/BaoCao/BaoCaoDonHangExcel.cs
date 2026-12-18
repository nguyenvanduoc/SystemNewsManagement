using ClosedXML.Excel;
using ThaiBeer.Areas.QuanTri.ViewModels;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Areas.QuanTri.BaoCao;

/// <summary>
/// Tạo báo cáo đơn hàng dạng Excel (.xlsx) bằng ClosedXML (giấy phép MIT). 4 sheet:
/// 1. Tổng hợp: kỳ báo cáo, số đơn theo trạng thái, tổng giá trị, doanh thu, thống kê theo ngày.
/// 2. Đơn hàng: mỗi đơn một dòng.
/// 3. Chi tiết sản phẩm: mỗi dòng sản phẩm của từng đơn.
/// 4. Theo sản phẩm: cộng dồn số lượng / doanh số theo sản phẩm (không tính đơn đã hủy).
/// Ô chữ ghi dạng văn bản (không bao giờ là công thức) nên nội dung khách nhập như "=..." không chạy được trong Excel.
/// </summary>
public class BaoCaoDonHangExcel
{
    /// <summary>Giới hạn số đơn mỗi file để không làm treo máy chủ / Excel.</summary>
    public const int SoDonToiDa = 50_000;

    private const string DinhDangTien = "#,##0\" đ\"";
    private const string DinhDangNgayGio = "dd/MM/yyyy HH:mm";
    private static readonly XLColor MauTieuDe = XLColor.FromHtml("#007A29");
    private static readonly XLColor MauNenNhat = XLColor.FromHtml("#EEF8F1");

    public byte[] Tao(IReadOnlyList<DonHang> donHangs, BoLocDonHang boLoc, string nguoiXuat)
    {
        using var wb = new XLWorkbook();
        wb.Properties.Title = "Báo cáo đơn hàng ThaiBeer";
        wb.Properties.Author = "ThaiBeer";

        TaoSheetTongHop(wb.AddWorksheet("Tổng hợp"), donHangs, boLoc, nguoiXuat);
        TaoSheetDonHang(wb.AddWorksheet("Đơn hàng"), donHangs);
        TaoSheetChiTiet(wb.AddWorksheet("Chi tiết sản phẩm"), donHangs);
        TaoSheetTheoSanPham(wb.AddWorksheet("Theo sản phẩm"), donHangs);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ---------- Sheet 1: Tổng hợp ----------
    private static void TaoSheetTongHop(IXLWorksheet ws, IReadOnlyList<DonHang> ds, BoLocDonHang boLoc, string nguoiXuat)
    {
        ws.Cell("A1").Value = "BÁO CÁO ĐƠN HÀNG THAIBEER";
        ws.Range("A1:E1").Merge().Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(MauTieuDe);

        var dong = 3;
        void ThongTin(string nhan, XLCellValue giaTri, string? dinhDang = null)
        {
            ws.Cell(dong, 1).Value = nhan;
            ws.Cell(dong, 1).Style.Font.SetBold();
            ws.Cell(dong, 2).Value = giaTri;
            if (dinhDang != null) ws.Cell(dong, 2).Style.NumberFormat.Format = dinhDang;
            ws.Cell(dong, 2).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Left);
            dong++;
        }
        ThongTin("Kỳ báo cáo", boLoc.MoTaKy());
        ThongTin("Trạng thái", boLoc.TrangThai == null ? "Tất cả" : TrangThaiDonHang.Ten(boLoc.TrangThai));
        if (boLoc.TuKhoa != null) ThongTin("Từ khóa tìm", boLoc.TuKhoa);
        ThongTin("Người xuất", nguoiXuat);
        ThongTin("Thời điểm xuất", DateTime.UtcNow.AddHours(7), DinhDangNgayGio);
        dong++;

        var khongHuy = ds.Where(d => d.TrangThai != TrangThaiDonHang.DaHuy).ToList();
        var hoanThanh = ds.Where(d => d.TrangThai == TrangThaiDonHang.HoanThanh).ToList();
        ThongTin("Tổng số đơn", ds.Count, "#,##0");
        ThongTin("Tổng giá trị đơn (không tính đơn hủy)", khongHuy.Sum(d => d.TongTien ?? 0), DinhDangTien);
        ThongTin("Doanh thu (đơn hoàn thành)", hoanThanh.Sum(d => d.TongTien ?? 0), DinhDangTien);
        ThongTin("Tổng phí ship (không tính đơn hủy)", khongHuy.Sum(d => d.PhiShip ?? 0), DinhDangTien);
        ThongTin("Giá trị trung bình / đơn (không tính đơn hủy)", khongHuy.Count == 0 ? 0 : Math.Round(khongHuy.Sum(d => d.TongTien ?? 0) / khongHuy.Count), DinhDangTien);
        dong++;

        // Số đơn theo trạng thái
        ws.Cell(dong, 1).Value = "Theo trạng thái";
        ws.Cell(dong, 1).Style.Font.SetBold().Font.SetFontColor(MauTieuDe);
        dong++;
        var batDauBang = dong;
        TieuDeBang(ws, dong++, "Trạng thái", "Số đơn", "Tổng tiền");
        foreach (var tt in TrangThaiDonHang.TatCa)
        {
            var nhom = ds.Where(d => d.TrangThai == tt).ToList();
            ws.Cell(dong, 1).Value = TrangThaiDonHang.Ten(tt);
            ws.Cell(dong, 2).Value = nhom.Count;
            ws.Cell(dong, 3).Value = nhom.Sum(d => d.TongTien ?? 0);
            ws.Cell(dong, 3).Style.NumberFormat.Format = DinhDangTien;
            dong++;
        }
        KeBang(ws.Range(batDauBang, 1, dong - 1, 3));
        dong++;

        // Thống kê theo ngày (giờ Việt Nam)
        ws.Cell(dong, 1).Value = "Theo ngày";
        ws.Cell(dong, 1).Style.Font.SetBold().Font.SetFontColor(MauTieuDe);
        dong++;
        batDauBang = dong;
        TieuDeBang(ws, dong++, "Ngày", "Số đơn", "Tổng giá trị (không tính hủy)", "Doanh thu (hoàn thành)", "Số đơn hủy");
        foreach (var g in ds.GroupBy(d => d.NgayTao.AddHours(7).Date).OrderBy(g => g.Key))
        {
            ws.Cell(dong, 1).Value = g.Key;
            ws.Cell(dong, 1).Style.NumberFormat.Format = "dd/MM/yyyy";
            ws.Cell(dong, 2).Value = g.Count();
            ws.Cell(dong, 3).Value = g.Where(d => d.TrangThai != TrangThaiDonHang.DaHuy).Sum(d => d.TongTien ?? 0);
            ws.Cell(dong, 4).Value = g.Where(d => d.TrangThai == TrangThaiDonHang.HoanThanh).Sum(d => d.TongTien ?? 0);
            ws.Cell(dong, 5).Value = g.Count(d => d.TrangThai == TrangThaiDonHang.DaHuy);
            ws.Range(dong, 3, dong, 4).Style.NumberFormat.Format = DinhDangTien;
            dong++;
        }
        if (dong > batDauBang + 1)
        {
            // Dòng cộng: dùng công thức để người xem sửa / lọc vẫn đúng
            ws.Cell(dong, 1).Value = "Cộng";
            ws.Cell(dong, 2).FormulaA1 = $"SUM(B{batDauBang + 1}:B{dong - 1})";
            ws.Cell(dong, 3).FormulaA1 = $"SUM(C{batDauBang + 1}:C{dong - 1})";
            ws.Cell(dong, 4).FormulaA1 = $"SUM(D{batDauBang + 1}:D{dong - 1})";
            ws.Cell(dong, 5).FormulaA1 = $"SUM(E{batDauBang + 1}:E{dong - 1})";
            ws.Range(dong, 3, dong, 4).Style.NumberFormat.Format = DinhDangTien;
            ws.Range(dong, 1, dong, 5).Style.Font.SetBold().Fill.SetBackgroundColor(MauNenNhat);
            dong++;
        }
        else
        {
            ws.Cell(dong, 1).Value = "Không có đơn nào trong kỳ.";
            dong++;
        }
        KeBang(ws.Range(batDauBang, 1, dong - 1, 5));

        ws.Column(1).Width = 44;
        ws.Columns(2, 5).Width = 24;
        ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        ws.PageSetup.FitToPages(1, 0);
    }

    // ---------- Sheet 2: Đơn hàng ----------
    private static void TaoSheetDonHang(IXLWorksheet ws, IReadOnlyList<DonHang> ds)
    {
        var cot = new[] { "Mã đơn", "Ngày đặt", "Trạng thái", "Kênh", "Khách hàng", "Số điện thoại", "Email", "Địa chỉ giao",
            "Số dòng SP", "Tổng số lượng", "Tạm tính", "Phí ship", "Tổng tiền", "Thanh toán", "Mã vận đơn", "Ghi chú khách", "Ghi chú nội bộ" };
        TieuDeBang(ws, 1, cot);
        var dong = 2;
        foreach (var d in ds)
        {
            ws.Cell(dong, 1).Value = d.MaDonHang;
            ws.Cell(dong, 2).Value = d.NgayTao.AddHours(7);
            ws.Cell(dong, 3).Value = TrangThaiDonHang.Ten(d.TrangThai);
            ws.Cell(dong, 4).Value = KenhBanHang.Ten(d.KenhBan);
            ws.Cell(dong, 5).Value = d.HoTen;
            ws.Cell(dong, 6).Value = d.SoDienThoai;          // chữ: giữ số 0 ở đầu
            ws.Cell(dong, 7).Value = d.Email ?? "";
            ws.Cell(dong, 8).Value = d.DiaChi;
            ws.Cell(dong, 9).Value = d.ChiTiets.Count;
            ws.Cell(dong, 10).Value = d.ChiTiets.Sum(c => c.SoLuong);
            ws.Cell(dong, 11).Value = d.TamTinh;
            GhiTienCoTheTrong(ws.Cell(dong, 12), d.PhiShip, "Chưa có");
            GhiTienCoTheTrong(ws.Cell(dong, 13), d.TongTien, "Chờ báo giá");
            ws.Cell(dong, 14).Value = d.PhuongThucThanhToan == "COD" ? "Thanh toán khi nhận (COD)" : d.PhuongThucThanhToan;
            ws.Cell(dong, 15).Value = d.MaVanDon ?? "";
            ws.Cell(dong, 16).Value = d.GhiChu ?? "";
            ws.Cell(dong, 17).Value = d.GhiChuNoiBo ?? "";
            dong++;
        }
        ws.Column(2).Style.NumberFormat.Format = DinhDangNgayGio;
        ws.Column(6).Style.NumberFormat.Format = "@";
        ws.Column(11).Style.NumberFormat.Format = DinhDangTien;
        HoanThienBang(ws, dong - 1, cot.Length, new Dictionary<int, double> { [8] = 45, [16] = 35, [17] = 35 });
    }

    // ---------- Sheet 3: Chi tiết sản phẩm ----------
    private static void TaoSheetChiTiet(IXLWorksheet ws, IReadOnlyList<DonHang> ds)
    {
        var cot = new[] { "Mã đơn", "Ngày đặt", "Trạng thái", "Khách hàng", "Sản phẩm", "Quy cách", "Số lượng", "Đơn giá", "Thành tiền" };
        TieuDeBang(ws, 1, cot);
        var dong = 2;
        foreach (var d in ds)
            foreach (var c in d.ChiTiets.OrderBy(c => c.Id))
            {
                ws.Cell(dong, 1).Value = d.MaDonHang;
                ws.Cell(dong, 2).Value = d.NgayTao.AddHours(7);
                ws.Cell(dong, 3).Value = TrangThaiDonHang.Ten(d.TrangThai);
                ws.Cell(dong, 4).Value = d.HoTen;
                ws.Cell(dong, 5).Value = c.TenSanPham;
                ws.Cell(dong, 6).Value = c.QuyCach ?? "";
                ws.Cell(dong, 7).Value = c.SoLuong;
                GhiTienCoTheTrong(ws.Cell(dong, 8), c.DonGia > 0 ? c.DonGia : null, "Chờ báo giá");
                GhiTienCoTheTrong(ws.Cell(dong, 9), c.DonGia > 0 ? c.ThanhTien : null, "Chờ báo giá");
                dong++;
            }
        ws.Column(2).Style.NumberFormat.Format = DinhDangNgayGio;
        HoanThienBang(ws, dong - 1, cot.Length, new Dictionary<int, double> { [5] = 40 });
    }

    // ---------- Sheet 4: Theo sản phẩm ----------
    private static void TaoSheetTheoSanPham(IXLWorksheet ws, IReadOnlyList<DonHang> ds)
    {
        var cot = new[] { "Sản phẩm", "Quy cách", "Số đơn", "Tổng số lượng", "Doanh số (đã có giá)", "SL chờ báo giá" };
        TieuDeBang(ws, 1, cot);
        var nhom = ds.Where(d => d.TrangThai != TrangThaiDonHang.DaHuy)
            .SelectMany(d => d.ChiTiets.Select(c => new { DonId = d.Id, c }))
            .GroupBy(x => new { Ten = x.c.TenSanPham, QuyCach = x.c.QuyCach ?? "" })
            .Select(g => new
            {
                g.Key.Ten, g.Key.QuyCach,
                SoDon = g.Select(x => x.DonId).Distinct().Count(),
                SoLuong = g.Sum(x => x.c.SoLuong),
                DoanhSo = g.Where(x => x.c.DonGia > 0).Sum(x => x.c.ThanhTien),
                ChoBaoGia = g.Where(x => x.c.DonGia <= 0).Sum(x => x.c.SoLuong)
            })
            .OrderByDescending(x => x.DoanhSo).ThenByDescending(x => x.SoLuong)
            .ToList();
        var dong = 2;
        foreach (var x in nhom)
        {
            ws.Cell(dong, 1).Value = x.Ten;
            ws.Cell(dong, 2).Value = x.QuyCach;
            ws.Cell(dong, 3).Value = x.SoDon;
            ws.Cell(dong, 4).Value = x.SoLuong;
            ws.Cell(dong, 5).Value = x.DoanhSo;
            ws.Cell(dong, 6).Value = x.ChoBaoGia;
            dong++;
        }
        ws.Column(5).Style.NumberFormat.Format = DinhDangTien;
        ws.Cell(dong + 1, 1).Value = "Không tính đơn đã hủy. \"Doanh số\" chỉ cộng các dòng đã có giá.";
        ws.Cell(dong + 1, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);
        HoanThienBang(ws, dong - 1, cot.Length, new Dictionary<int, double> { [1] = 40 });
    }

    // ---------- Tiện ích định dạng ----------
    private static void TieuDeBang(IXLWorksheet ws, int dong, params string[] cot)
    {
        for (var i = 0; i < cot.Length; i++) ws.Cell(dong, i + 1).Value = cot[i];
        var r = ws.Range(dong, 1, dong, cot.Length);
        r.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(MauTieuDe)
            .Alignment.SetVertical(XLAlignmentVerticalValues.Center).Alignment.SetWrapText(true);
    }

    private static void KeBang(IXLRange r)
    {
        r.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorder(XLBorderStyleValues.Thin)
            .Border.SetOutsideBorderColor(XLColor.FromHtml("#CFE0D5")).Border.SetInsideBorderColor(XLColor.FromHtml("#CFE0D5"));
    }

    /// <summary>Tiền có thể chưa có (đơn chờ báo giá): ghi chữ thay vì số 0 để không cộng nhầm.</summary>
    private static void GhiTienCoTheTrong(IXLCell o, decimal? tien, string khiTrong)
    {
        if (tien.HasValue)
        {
            o.Value = tien.Value;
            o.Style.NumberFormat.Format = DinhDangTien;
        }
        else
        {
            o.Value = khiTrong;
            o.Style.Font.SetFontColor(XLColor.FromHtml("#B45309"));
        }
    }

    /// <summary>Cố định dòng tiêu đề, bật lọc cột, kẻ bảng, tự giãn cột (có giới hạn), in ngang vừa khổ giấy.</summary>
    private static void HoanThienBang(IXLWorksheet ws, int dongCuoi, int soCot, IDictionary<int, double>? rongToiDa = null)
    {
        ws.SheetView.FreezeRows(1);
        if (dongCuoi >= 1) ws.Range(1, 1, Math.Max(dongCuoi, 1), soCot).SetAutoFilter();
        if (dongCuoi >= 2) KeBang(ws.Range(1, 1, dongCuoi, soCot));
        ws.Columns(1, soCot).AdjustToContents(1, Math.Min(Math.Max(dongCuoi, 1), 500));
        for (var c = 1; c <= soCot; c++)
        {
            var toiDa = rongToiDa != null && rongToiDa.TryGetValue(c, out var r) ? r : 30;
            if (ws.Column(c).Width > toiDa) ws.Column(c).Width = toiDa;
            if (ws.Column(c).Width < 10) ws.Column(c).Width = 10;
        }
        ws.Row(1).Height = 30;
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.SetRowsToRepeatAtTop(1, 1);
    }
}
