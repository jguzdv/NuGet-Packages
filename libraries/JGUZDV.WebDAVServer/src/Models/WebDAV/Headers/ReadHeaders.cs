using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Common headers for file retrieval.</summary>
public abstract class ReadHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues Range { get; } = request.Headers.Range;
    public StringValues IfRange { get; } = request.Headers.IfRange;
}
