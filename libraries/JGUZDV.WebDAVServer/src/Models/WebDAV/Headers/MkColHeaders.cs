using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for MKCOL.</summary>
public sealed class MkColHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues ContentType { get; } = request.Headers.ContentType;
    public long? ContentLength { get; } = request.ContentLength;
    public static ValueTask<MkColHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MkColHeaders(context.Request));
}
