namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for GET.</summary>
public sealed class GetHeaders(HttpRequest request) : ReadHeaders(request)
{
    /// <summary>Binds GET headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed GET headers.</returns>
    public static ValueTask<GetHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new GetHeaders(context.Request));
}
