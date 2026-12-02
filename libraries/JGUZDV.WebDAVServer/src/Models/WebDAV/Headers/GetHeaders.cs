namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for GET.</summary>
public sealed class GetHeaders(HttpRequest request) : ReadHeaders(request)
{
    public static ValueTask<GetHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new GetHeaders(context.Request));
}
