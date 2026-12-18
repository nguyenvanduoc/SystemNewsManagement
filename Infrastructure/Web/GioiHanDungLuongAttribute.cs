using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ThaiBeer.Infrastructure.Web;

/// <summary>
/// Chặn yêu cầu có dữ liệu gửi lên lớn hơn giới hạn, TRƯỚC khi đọc / bind dữ liệu: trả 413 gọn gàng.
/// (Dùng [RequestSizeLimit] thì Kestrel ném BadHttpRequestException, ở Production bị trang lỗi đổi thành 500 và ghi log lỗi
/// mỗi lần, kẻ phá có thể làm đầy log.)
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class GioiHanDungLuongAttribute : Attribute, IResourceFilter
{
    private readonly long _toiDa;

    public GioiHanDungLuongAttribute(long toiDaByte) => _toiDa = toiDaByte;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var http = context.HttpContext;
        if (http.Request.ContentLength > _toiDa)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
            return;
        }
        // Gửi kiểu "chunked" (không có Content-Length): vẫn giới hạn ở tầng máy chủ
        var tinhNang = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (tinhNang is { IsReadOnly: false }) tinhNang.MaxRequestBodySize = _toiDa;
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
