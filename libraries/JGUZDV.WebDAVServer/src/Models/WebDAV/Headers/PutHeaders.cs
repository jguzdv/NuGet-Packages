using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PUT.</summary>
public sealed class PutHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues ContentType { get; } = request.Headers.ContentType;
    public long? ContentLength { get; } = request.ContentLength;
    public StringValues ContentRange { get; } = request.Headers.ContentRange;
    public StringValues ContentEncoding { get; } = request.Headers.ContentEncoding;
    public static ValueTask<PutHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PutHeaders(context.Request));
}
