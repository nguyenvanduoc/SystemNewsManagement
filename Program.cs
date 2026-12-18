using System.IO.Compression;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using ThaiBeer.Areas.QuanTri.Filters;
using ThaiBeer.Core.Interfaces;
using ThaiBeer.Infrastructure.Data;
using ThaiBeer.Infrastructure.Repositories;
using ThaiBeer.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Cấu hình Chuỗi kết nối SQL Server (Quản lý duy nhất tại appsettings.json)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Không tìm thấy chuỗi kết nối 'DefaultConnection' trong appsettings.json.");

// EF Core 8 (Phân hệ Quản trị & Schema Migration)
builder.Services.AddDbContext<ThaiBeerDbContext>(options =>
{
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null);
    });
});

// Dapper Factory (Storefront High-Performance Read)
builder.Services.AddSingleton<IDbConnectionFactory>(_ => new SqlConnectionFactory(connectionString));

// Đăng ký Repository & Services
builder.Services.AddScoped<ISanPhamReadRepository, DapperSanPhamReadRepository>();
builder.Services.AddScoped<IImageOptimizerService, WebPOptimizerService>();
builder.Services.AddScoped<ICacheInvalidatorService, CacheInvalidatorService>();
builder.Services.AddScoped<ITaiKhoanService, TaiKhoanService>();

// Thống kê truy cập: tra IP -> tỉnh thành (offline, nạp 1 lần) + ghi nhận lượt xem
builder.Services.AddSingleton<IpViTriService>();
builder.Services.AddScoped<ThongKeTruyCapService>();

// Giỏ hàng & đơn hàng: cấu hình phí ship / link sàn (giữ trên RAM) + nghiệp vụ tính tiền, tạo đơn
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CuaHangService>();
builder.Services.AddScoped<DonHangService>();
// Zalo ZNS tự động: đơn mới → báo Zalo shop (+ xác nhận cho khách); chuyển "Đang giao" → báo Zalo số khách.
// Tin được xếp vào bảng TinNhanZalos rồi tiến trình nền GuiZaloNenService gửi (thử lại khi lỗi, ngoài 6h-22h thì dời sáng).
// Cấu hình tại /quan-tri/cau-hinh-zalo; chưa bật thì chỉ ghi log, không gửi gì.
builder.Services.AddHttpClient(ThaiBeer.Infrastructure.Services.Zalo.ZaloZnsClient.TenHttpClient, c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddScoped<ThaiBeer.Infrastructure.Services.Zalo.CauHinhZaloService>();
builder.Services.AddSingleton<ThaiBeer.Infrastructure.Services.Zalo.ZaloZnsClient>();
builder.Services.AddSingleton<ThaiBeer.Infrastructure.Services.Zalo.TinHieuGuiZalo>();
builder.Services.AddHostedService<ThaiBeer.Infrastructure.Services.Zalo.GuiZaloNenService>();
builder.Services.AddScoped<IThongBaoDonHangService, ThaiBeer.Infrastructure.Services.Zalo.ThongBaoDonHangZaloService>();
// Báo cáo đơn hàng xuất Excel (ClosedXML) ở /quan-tri/don-hang/xuat-excel
builder.Services.AddSingleton<ThaiBeer.Areas.QuanTri.BaoCao.BaoCaoDonHangExcel>();

// Giới hạn API thống kê: tối đa 120 request/phút cho mỗi IP (chống spam làm sai số liệu / đầy database)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Trang thường (vd gửi đơn hàng) bị chặn: hiện thông báo dễ hiểu thay vì trang lỗi trắng
    options.OnRejected = async (ctx, ct) =>
    {
        if (!ctx.HttpContext.Request.Path.StartsWithSegments("/api"))
        {
            ctx.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await ctx.HttpContext.Response.WriteAsync(
                "<!DOCTYPE html><html lang=\"vi\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">" +
                "<body style=\"font-family:sans-serif;max-width:520px;margin:15vh auto;padding:0 20px;color:#1F2A24\">" +
                "<h1 style=\"color:#007A29;font-size:22px\">Bạn thao tác hơi nhanh</h1>" +
                "<p>Hệ thống tạm chặn vì nhận quá nhiều đơn từ thiết bị này trong thời gian ngắn. Vui lòng thử lại sau ít phút " +
                "hoặc gọi hotline <a href=\"tel:0965156658\">0965 156 658</a> để đặt hàng.</p><p><a href=\"/gio-hang\">← Quay lại giỏ hàng</a></p></body></html>", ct);
        }
    };
    options.AddPolicy(ThaiBeer.Controllers.ThongKeApiController.ChinhSachGioiHan, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "khong-ro",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // API tính giỏ hàng: tối đa 60 request/phút cho mỗi IP
    options.AddPolicy(ThaiBeer.Controllers.GioHangController.ChinhSachTinhTien, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "khong-ro",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // Gửi đơn hàng: tối đa 10 lần gửi / 10 phút cho mỗi IP (chống spam đơn ảo; lần gửi bị báo lỗi nhập liệu cũng tính)
    options.AddPolicy(ThaiBeer.Controllers.GioHangController.ChinhSachDatHang, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "khong-ro",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

// 2. Nén phản hồi HTTP (Brotli + Gzip) - Tối ưu FCP & TTFB < 100ms
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "image/svg+xml",
        "application/javascript",
        "text/css",
        "application/json"
    });
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest; // Tối ưu CPU trên hosting IIS
});

// 3. Cơ chế Output Caching trên RAM (ASP.NET Core 8)
builder.Services.AddOutputCache(options =>
{
    // Chính sách cơ sở mặc định. Gắn tag 'noi_dung_tag' để mọi trang được cache theo chính sách này (vd chi tiết sản phẩm)
    // cũng bị xóa khi quản trị viên sửa nội dung / giá / phí ship (xem CacheInvalidatorService).
    options.AddBasePolicy(b => b.Cache().Tag("noi_dung_tag"));

    // Chính sách cho Trang Chủ (15 phút, gắn tag 'trang_chu_tag')
    options.AddPolicy("TrangChuCache", policy => policy
        .Expire(TimeSpan.FromMinutes(15))
        .Tag("trang_chu_tag"));

    // Chính sách cho Danh mục sản phẩm (30 phút, thay đổi theo phân trang và slug)
    options.AddPolicy("SanPhamCatalogCache", policy => policy
        .Expire(TimeSpan.FromMinutes(30))
        .SetVaryByQuery("trang", "tuKhoa", "sapXep")
        .SetVaryByRouteValue("slug")
        .Tag("san_pham_tag"));

    // Chính sách cho Chi tiết sản phẩm (60 phút)
    options.AddPolicy("SanPhamChiTietCache", policy => policy
        .Expire(TimeSpan.FromMinutes(60))
        .SetVaryByRouteValue("slug")
        .Tag("san_pham_tag"));

    // Chính sách cho Tin tức
    options.AddPolicy("TinTucCache", policy => policy
        .Expire(TimeSpan.FromMinutes(30))
        .SetVaryByRouteValue("slug")
        .Tag("tin_tuc_tag"));
});

// 4. Cấu hình Xác thực Quản trị Cookie (Đăng nhập tại /adminthaibeer)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/adminthaibeer";
        options.LogoutPath = "/adminthaibeer/dang-xuat";
        options.AccessDeniedPath = "/adminthaibeer/khong-co-quyen"; // đã đăng nhập nhưng không đủ vai trò
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.Name = "ThaiBeer_Admin_Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        // Mỗi request mang cookie đăng nhập: kiểm tra tài khoản trong bảng NguoiDungs còn hoạt động
        // và mã bảo mật (MaBaoMat) còn khớp. Đổi mật khẩu / vô hiệu hóa tài khoản => phiên cũ bị đăng xuất ngay.
        // Cookie của cơ chế đăng nhập cũ (không có Id người dùng) cũng bị loại bỏ.
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async ctx =>
            {
                var idText = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var maBaoMat = ctx.Principal?.FindFirstValue(TaiKhoanService.ClaimMaBaoMat);
                var taiKhoanService = ctx.HttpContext.RequestServices.GetRequiredService<ITaiKhoanService>();

                if (!int.TryParse(idText, out var id) || !await taiKhoanService.PhienConHopLeAsync(id, maBaoMat))
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

// 5. Cấu hình MVC Controllers & Views
builder.Services.AddControllersWithViews(options =>
{
    // Tài khoản mới tạo / vừa được đặt lại mật khẩu: bắt buộc đổi mật khẩu trước khi dùng trang Quản trị
    options.Filters.Add<BatBuocDoiMatKhauFilter>();
});

var app = builder.Build();

// Khởi tạo Database & Dữ liệu mẫu ban đầu (Auto Migration/Seed)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ThaiBeerDbContext>();
        var initLogger = services.GetRequiredService<ILogger<Program>>();
        await DbInitializer.KhoiTaoDuLieuMauAsync(context, app.Configuration, initLogger);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Lỗi khi tự động khởi tạo cơ sở dữ liệu mẫu ThaiBeer.");
    }
}

// 6. Cấu hình HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Yêu cầu sai định dạng / quá lớn (BadHttpRequestException của Kestrel): trả đúng mã 400/413,
// không để trang lỗi đổi thành 500 và ghi log lỗi mỗi lần (tránh bị spam làm đầy log).
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;
    }
});

app.UseHttpsRedirection();
app.UseResponseCompression();

// Trang có dữ liệu riêng tư (Quản trị, đăng nhập, giỏ hàng, đặt hàng): trình duyệt / proxy KHÔNG được lưu lại
// (máy dùng chung bấm Back không xem lại được đơn hàng, SĐT khách) và máy tìm kiếm không lập chỉ mục.
app.Use(async (context, next) =>
{
    var duongDan = context.Request.Path;
    if (duongDan.StartsWithSegments("/quan-tri") || duongDan.StartsWithSegments("/adminthaibeer")
        || duongDan.StartsWithSegments("/gio-hang") || duongDan.StartsWithSegments("/dat-hang")
        || duongDan.StartsWithSegments("/api/gio-hang"))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, max-age=0";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            return Task.CompletedTask;
        });
    }
    await next();
});

// Ảnh thu nhỏ theo yêu cầu: /uploads/...?w=480 (tạo 1 lần, lưu App_Data/anh-thu-nho) - phải đứng trước UseStaticFiles
app.UseMiddleware<AnhThuNhoMiddleware>();

// Phục vụ tệp tĩnh với Cache-Control 30 ngày trên client
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx => 
    {
        const int durationInSeconds = 60 * 60 * 24 * 30; // 30 ngày
        ctx.Context.Response.Headers.Append("Cache-Control", $"public,max-age={durationInSeconds}");
    }
});

app.UseRouting();

// Output Caching trên RAM
app.UseOutputCache();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Routing: Phân hệ Quản trị (Areas/QuanTri)
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=TongQuan}/{action=Index}/{id?}");

// Routing: Storefront Mặc định
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=TrangChu}/{action=Index}/{id?}");

app.Run();
