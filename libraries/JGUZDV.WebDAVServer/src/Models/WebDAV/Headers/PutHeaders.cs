using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PUT.</summary>
public sealed class PutHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    /// <summary>Gets the request Content-Type values.</summary>
    public StringValues ContentType { get; } = request.Headers.ContentType;
    /// <summary>Gets the request content length, if known.</summary>
    public long? ContentLength { get; } = request.ContentLength;
    /// <summary>Gets the Content-Range header values.</summary>
    public StringValues ContentRange { get; } = request.Headers.ContentRange;
    /// <summary>Gets the Content-Encoding header values.</summary>
    public StringValues ContentEncoding { get; } = request.Headers.ContentEncoding;
    /// <summary>Binds PUT headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed PUT headers.</returns>
    public static ValueTask<PutHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PutHeaders(context.Request));
}
