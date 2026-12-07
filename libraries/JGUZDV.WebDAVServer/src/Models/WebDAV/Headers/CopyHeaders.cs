namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for COPY.</summary>
public sealed class CopyHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    /// <summary>Binds COPY headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed COPY headers.</returns>
    public static ValueTask<CopyHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new CopyHeaders(context.Request));
}
