using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for MKCOL.</summary>
public sealed class MkColHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    /// <summary>Gets the request Content-Type values.</summary>
    public StringValues ContentType { get; } = request.Headers.ContentType;
    /// <summary>Gets the request content length, if known.</summary>
    public long? ContentLength { get; } = request.ContentLength;
    /// <summary>Binds MKCOL headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed MKCOL headers.</returns>
    public static ValueTask<MkColHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MkColHeaders(context.Request));
}
