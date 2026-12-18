using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace ThaiBeer.Infrastructure.Services.Zalo;

/// <summary>Kết quả một lần gửi ZNS.</summary>
public record KetQuaGuiZns(bool ThanhCong, int MaLoi, string ThongBao, string? MsgId)
{
    /// <summary>Lỗi do dữ liệu / mẫu / số điện thoại sai: thử lại cũng không được.</summary>
    public bool LoiVinhVien { get; init; }
}

public class LoiKetNoiZalo : Exception
{
    public LoiKetNoiZalo(string message) : base(message) { }
}

/// <summary>
/// Gọi API Zalo:
/// - Làm mới access token: POST https://oauth.zaloapp.com/v4/oa/access_token (header secret_key; form app_id, refresh_token,
///   grant_type=refresh_token). Mỗi lần làm mới Zalo trả refresh token MỚI và token cũ hết hiệu lực, nên lưu lại ngay vào database.
/// - Gửi tin ZNS: POST https://business.openapi.zalo.me/message/template (header access_token; JSON phone, template_id,
///   template_data, tracking_id).
/// Địa chỉ API đọc từ cấu hình Zalo:OAuthUrl / Zalo:ZnsUrl (mặc định là địa chỉ thật; môi trường test trỏ sang máy giả lập).
/// </summary>
public class ZaloZnsClient
{
    public const string TenHttpClient = "Zalo";

    // Mã lỗi Zalo báo access token sai / hết hạn → làm mới token rồi gửi lại 1 lần
    private static readonly int[] MaLoiToken = { -124, -216, -220 };

    private static readonly SemaphoreSlim _khoaLamMoi = new(1, 1);

    private readonly IHttpClientFactory _httpFactory;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ZaloZnsClient> _logger;
    private readonly string _oauthUrl;
    private readonly string _znsUrl;

    public ZaloZnsClient(IHttpClientFactory httpFactory, IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<ZaloZnsClient> logger)
    {
        _httpFactory = httpFactory;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _oauthUrl = config["Zalo:OAuthUrl"] ?? "https://oauth.zaloapp.com/v4/oa/access_token";
        _znsUrl = config["Zalo:ZnsUrl"] ?? "https://business.openapi.zalo.me/message/template";
    }

    /// <summary>Gửi 1 tin ZNS. Token hết hạn thì tự làm mới và gửi lại 1 lần.</summary>
    public async Task<KetQuaGuiZns> GuiAsync(string soDienThoai84, string templateId, IDictionary<string, string> duLieu, string trackingId, CancellationToken ct = default)
    {
        var token = await LayAccessTokenAsync(false, ct);
        var kq = await GuiMotLanAsync(token, soDienThoai84, templateId, duLieu, trackingId, ct);
        if (!kq.ThanhCong && MaLoiToken.Contains(kq.MaLoi))
        {
            token = await LayAccessTokenAsync(true, ct);
            kq = await GuiMotLanAsync(token, soDienThoai84, templateId, duLieu, trackingId, ct);
        }
        return kq;
    }

    /// <summary>Lấy access token còn hạn (lưu trong database); hết hạn / bắt buộc thì làm mới bằng refresh token.</summary>
    public async Task<string> LayAccessTokenAsync(bool batBuocLamMoi, CancellationToken ct = default)
    {
        await _khoaLamMoi.WaitAsync(ct);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var cauHinhSvc = scope.ServiceProvider.GetRequiredService<CauHinhZaloService>();
            var ch = await cauHinhSvc.LayAsync(boQuaCache: true);

            if (!batBuocLamMoi && ch.AccessToken != null && ch.AccessTokenHetHan > DateTime.UtcNow.AddMinutes(5))
                return ch.AccessToken;

            if (!ch.DuThongTinKetNoi)
                throw new LoiKetNoiZalo("Chưa nhập đủ App ID, Secret key và Refresh token Zalo.");

            using var http = _httpFactory.CreateClient(TenHttpClient);
            using var yc = new HttpRequestMessage(HttpMethod.Post, _oauthUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["app_id"] = ch.AppId!,
                    ["refresh_token"] = ch.RefreshToken!,
                    ["grant_type"] = "refresh_token"
                })
            };
            yc.Headers.Add("secret_key", ch.SecretKey);

            using var tl = await http.SendAsync(yc, ct);
            var noiDung = await tl.Content.ReadAsStringAsync(ct);
            JsonElement json;
            try { json = JsonDocument.Parse(noiDung).RootElement; }
            catch (JsonException) { throw new LoiKetNoiZalo($"Zalo trả về dữ liệu không đọc được (HTTP {(int)tl.StatusCode})."); }

            var accessToken = DocChuoi(json, "access_token");
            var refreshToken = DocChuoi(json, "refresh_token");
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(refreshToken))
            {
                var loi = DocChuoi(json, "error_description") ?? DocChuoi(json, "message") ?? DocChuoi(json, "error_name") ?? noiDung;
                throw new LoiKetNoiZalo("Làm mới token Zalo thất bại: " + CatNgan(loi, 300) +
                                        ". Có thể refresh token đã hết hạn / đã dùng: lấy refresh token mới trong Zalo API Explorer và nhập lại.");
            }

            var giay = int.TryParse(DocChuoi(json, "expires_in"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var e) ? e : 3600;
            var bayGio = DateTime.UtcNow;
            await cauHinhSvc.GhiAsync(new Dictionary<string, string?>
            {
                [nameof(CauHinhZalo.AccessToken)] = accessToken,
                [nameof(CauHinhZalo.RefreshToken)] = refreshToken,
                [nameof(CauHinhZalo.AccessTokenHetHan)] = bayGio.AddSeconds(giay).ToString("o"),
                [nameof(CauHinhZalo.LanLamMoiCuoi)] = bayGio.ToString("o")
            });
            _logger.LogInformation("Đã làm mới access token Zalo, hết hạn sau {Giay} giây.", giay);
            return accessToken;
        }
        finally
        {
            _khoaLamMoi.Release();
        }
    }

    private async Task<KetQuaGuiZns> GuiMotLanAsync(string token, string soDienThoai84, string templateId, IDictionary<string, string> duLieu, string trackingId, CancellationToken ct)
    {
        using var http = _httpFactory.CreateClient(TenHttpClient);
        using var yc = new HttpRequestMessage(HttpMethod.Post, _znsUrl)
        {
            Content = JsonContent.Create(new
            {
                phone = soDienThoai84,
                template_id = templateId,
                template_data = duLieu,
                tracking_id = trackingId
            })
        };
        yc.Headers.Add("access_token", token);

        using var tl = await http.SendAsync(yc, ct);
        var noiDung = await tl.Content.ReadAsStringAsync(ct);
        JsonElement json;
        try { json = JsonDocument.Parse(noiDung).RootElement; }
        catch (JsonException) { return new KetQuaGuiZns(false, (int)tl.StatusCode, $"Zalo trả về dữ liệu không đọc được (HTTP {(int)tl.StatusCode})", null); }

        var maLoi = int.TryParse(DocChuoi(json, "error"), out var m) ? m : -1;
        var thongBao = DocChuoi(json, "message") ?? "";
        string? msgId = null;
        if (json.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            msgId = DocChuoi(data, "msg_id");

        if (maLoi == 0)
            return new KetQuaGuiZns(true, 0, "Thành công", msgId);

        // Lỗi về token / mạng / quá tải thì thử lại được; còn lại (sai mẫu, sai số, thiếu tham số...) thử lại vô ích
        var thuLaiDuoc = MaLoiToken.Contains(maLoi) || (int)tl.StatusCode >= 500 || maLoi is -32 or -1;
        return new KetQuaGuiZns(false, maLoi, CatNgan($"Lỗi {maLoi}: {thongBao}", 400), null) { LoiVinhVien = !thuLaiDuoc };
    }

    private static string? DocChuoi(JsonElement e, string ten)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(ten, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.Null => null,
            _ => v.GetRawText()
        };
    }

    private static string CatNgan(string s, int toiDa) => s.Length <= toiDa ? s : s[..toiDa];
}
