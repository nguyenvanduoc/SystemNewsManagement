using System.Globalization;

namespace ThaiBeer.Areas.QuanTri.ViewModels;

/// <summary>
/// Bộ lọc đơn hàng dùng chung cho màn hình danh sách (/quan-tri/don-hang) và báo cáo Excel (/quan-tri/don-hang/xuat-excel),
/// nên số liệu trên màn hình và trong file Excel luôn khớp nhau.
/// Kỳ (Ky): ngay | tuan | thang | nam | khoang (từ ngày – đến ngày). Mọi mốc ngày tính theo giờ Việt Nam.
/// </summary>
public class BoLocDonHang
{
    public const string KyNgay = "ngay";
    public const string KyTuan = "tuan";
    public const string KyThang = "thang";
    public const string KyNam = "nam";
    public const string KyKhoang = "khoang";

    public static readonly IReadOnlyDictionary<string, string> TenKy = new Dictionary<string, string>
    {
        [""] = "Tất cả thời gian",
        [KyNgay] = "Theo ngày",
        [KyTuan] = "Theo tuần",
        [KyThang] = "Theo tháng",
        [KyNam] = "Theo năm",
        [KyKhoang] = "Từ ngày – đến ngày"
    };

    public string? TrangThai { get; set; }
    public string? TuKhoa { get; set; }

    /// <summary>Kiểu kỳ lọc; trống = tất cả thời gian.</summary>
    public string? Ky { get; set; }

    /// <summary>Ngày chọn (kỳ ngày) hoặc một ngày bất kỳ trong tuần (kỳ tuần).</summary>
    public DateTime? Ngay { get; set; }
    public int? Thang { get; set; }
    public int? Nam { get; set; }
    public DateTime? TuNgay { get; set; }
    public DateTime? DenNgay { get; set; }

    public int Trang { get; set; } = 1;

    /// <summary>Giờ Việt Nam hiện tại (UTC+7, Việt Nam không đổi giờ theo mùa).</summary>
    public static DateTime HomNayVn => DateTime.UtcNow.AddHours(7).Date;

    /// <summary>
    /// Chuẩn hóa: bỏ giá trị lạ, điền mặc định còn thiếu (vd chọn "Theo tháng" mà chưa chọn tháng → tháng này).
    /// Dữ liệu cũ chỉ có tuNgay/denNgay (không có ky) được hiểu là "Từ ngày – đến ngày".
    /// </summary>
    public BoLocDonHang ChuanHoa()
    {
        TuKhoa = string.IsNullOrWhiteSpace(TuKhoa) ? null : TuKhoa.Trim();
        if (string.IsNullOrEmpty(Ky) && (TuNgay.HasValue || DenNgay.HasValue)) Ky = KyKhoang;
        if (Ky != null && !TenKy.ContainsKey(Ky)) Ky = null;

        var homNay = HomNayVn;
        switch (Ky)
        {
            case KyNgay:
            case KyTuan:
                Ngay = (Ngay ?? homNay).Date;
                break;
            case KyThang:
                Thang = Thang is >= 1 and <= 12 ? Thang : homNay.Month;
                Nam = Nam is >= 2000 and <= 2100 ? Nam : homNay.Year;
                break;
            case KyNam:
                Nam = Nam is >= 2000 and <= 2100 ? Nam : homNay.Year;
                break;
            case KyKhoang:
                // Gõ ngược (từ > đến) thì đổi chỗ cho người dùng
                if (TuNgay > DenNgay) (TuNgay, DenNgay) = (DenNgay, TuNgay);
                break;
        }
        if (Trang < 1) Trang = 1;
        return this;
    }

    /// <summary>Khoảng ngày (giờ VN, tính cả 2 đầu) của kỳ đang chọn; null = không giới hạn phía đó.</summary>
    public (DateTime? Tu, DateTime? Den) KhoangNgay()
    {
        switch (Ky)
        {
            case KyNgay:
                return (Ngay!.Value, Ngay.Value);
            case KyTuan:
            {
                // Tuần từ Thứ Hai đến Chủ Nhật
                var lechThu = ((int)Ngay!.Value.DayOfWeek + 6) % 7;
                var thuHai = Ngay.Value.AddDays(-lechThu);
                return (thuHai, thuHai.AddDays(6));
            }
            case KyThang:
            {
                var dau = new DateTime(Nam!.Value, Thang!.Value, 1);
                return (dau, dau.AddMonths(1).AddDays(-1));
            }
            case KyNam:
                return (new DateTime(Nam!.Value, 1, 1), new DateTime(Nam.Value, 12, 31));
            case KyKhoang:
                return (TuNgay?.Date, DenNgay?.Date);
            default:
                return (null, null);
        }
    }

    /// <summary>Mốc UTC để lọc cột NgayTao (lưu UTC): [TuUtc, DenUtc).</summary>
    public (DateTime? TuUtc, DateTime? DenUtc) KhoangUtc()
    {
        var (tu, den) = KhoangNgay();
        return (tu?.AddHours(-7), den?.AddDays(1).AddHours(-7));
    }

    /// <summary>Mô tả kỳ để hiện trên màn hình và trong Excel, vd "Tháng 12/2026", "Tuần 14/12 – 20/12/2026".</summary>
    public string MoTaKy()
    {
        var (tu, den) = KhoangNgay();
        return Ky switch
        {
            KyNgay => "Ngày " + tu!.Value.ToString("dd/MM/yyyy"),
            KyTuan => $"Tuần {tu!.Value:dd/MM} – {den!.Value:dd/MM/yyyy}",
            KyThang => $"Tháng {Thang:00}/{Nam}",
            KyNam => $"Năm {Nam}",
            KyKhoang when tu.HasValue && den.HasValue => $"Từ {tu:dd/MM/yyyy} đến {den:dd/MM/yyyy}",
            KyKhoang when tu.HasValue => $"Từ {tu:dd/MM/yyyy}",
            KyKhoang when den.HasValue => $"Đến {den:dd/MM/yyyy}",
            _ => "Tất cả thời gian"
        };
    }

    /// <summary>Chuỗi query giữ bộ lọc (khi chuyển tab trạng thái / trang / xuất Excel).</summary>
    public string Query(string? trangThai = "__giu__", int? trang = null)
    {
        var tt = trangThai == "__giu__" ? TrangThai : trangThai;
        var q = new List<string>();
        void Them(string ten, string? giaTri) { if (!string.IsNullOrEmpty(giaTri)) q.Add(ten + "=" + Uri.EscapeDataString(giaTri)); }
        Them("trangThai", tt);
        Them("tuKhoa", TuKhoa);
        Them("ky", Ky);
        switch (Ky)
        {
            case KyNgay: case KyTuan: Them("ngay", Ngay?.ToString("yyyy-MM-dd")); break;
            case KyThang: Them("thang", Thang?.ToString(CultureInfo.InvariantCulture)); Them("nam", Nam?.ToString(CultureInfo.InvariantCulture)); break;
            case KyNam: Them("nam", Nam?.ToString(CultureInfo.InvariantCulture)); break;
            case KyKhoang: Them("tuNgay", TuNgay?.ToString("yyyy-MM-dd")); Them("denNgay", DenNgay?.ToString("yyyy-MM-dd")); break;
        }
        if (trang is > 1) Them("trang", trang.Value.ToString(CultureInfo.InvariantCulture));
        return q.Count == 0 ? "" : "?" + string.Join("&", q);
    }

    /// <summary>Các nút lọc nhanh: (nhãn, query) — giữ trạng thái và từ khóa đang lọc.</summary>
    public IEnumerable<(string Nhan, string Query, bool DangChon)> LocNhanh()
    {
        var homNay = HomNayVn;
        BoLocDonHang Tao(string? ky, DateTime? ngay = null, int? thang = null, int? nam = null) =>
            new() { TrangThai = TrangThai, TuKhoa = TuKhoa, Ky = ky, Ngay = ngay, Thang = thang, Nam = nam };
        var thangTruoc = homNay.AddMonths(-1);
        var ds = new (string, BoLocDonHang)[]
        {
            ("Hôm nay", Tao(KyNgay, homNay)),
            ("Hôm qua", Tao(KyNgay, homNay.AddDays(-1))),
            ("Tuần này", Tao(KyTuan, homNay)),
            ("Tuần trước", Tao(KyTuan, homNay.AddDays(-7))),
            ("Tháng này", Tao(KyThang, thang: homNay.Month, nam: homNay.Year)),
            ("Tháng trước", Tao(KyThang, thang: thangTruoc.Month, nam: thangTruoc.Year)),
            ("Năm nay", Tao(KyNam, nam: homNay.Year)),
            ("Tất cả", Tao(null))
        };
        var cuaToi = KhoangNgay();
        foreach (var (nhan, bl) in ds)
        {
            bl.ChuanHoa();
            yield return (nhan, bl.Query(), bl.Ky == Ky && bl.KhoangNgay() == cuaToi);
        }
    }
}
