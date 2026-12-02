using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Common headers for file retrieval.</summary>
public abstract class ReadHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    /// <summary>Gets the Range header values.</summary>
    public StringValues Range { get; } = request.Headers.Range;
    /// <summary>Gets the If-Range header values.</summary>
    public StringValues IfRange { get; } = request.Headers.IfRange;
}
