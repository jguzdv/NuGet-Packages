namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for COPY.</summary>
public sealed class CopyHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    public static ValueTask<CopyHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new CopyHeaders(context.Request));
}
