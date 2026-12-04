namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for HEAD.</summary>
public sealed class HeadHeaders(HttpRequest request) : ReadHeaders(request)
{
    /// <summary>Binds HEAD headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed HEAD headers.</returns>
    public static ValueTask<HeadHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new HeadHeaders(context.Request));
}
