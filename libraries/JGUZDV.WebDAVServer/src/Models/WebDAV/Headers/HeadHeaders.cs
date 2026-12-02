namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for HEAD.</summary>
public sealed class HeadHeaders(HttpRequest request) : ReadHeaders(request)
{
    public static ValueTask<HeadHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new HeadHeaders(context.Request));
}
