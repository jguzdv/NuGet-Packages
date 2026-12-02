using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Conditional headers shared by WebDAV requests.</summary>
public abstract class ConditionalRequestHeaders
{
    protected ConditionalRequestHeaders(HttpRequest request)
    {
        if (request.Headers.TryGetValue("If", out var ifValues))
        {
            if (!IfHeader.TryParse(string.Join(" ", ifValues.ToArray()), out var ifHeader))
            {
                throw new BadHttpRequestException("Invalid If header.");
            }

            If = ifHeader;
        }
        IfMatch = request.Headers.IfMatch;
        IfNoneMatch = request.Headers.IfNoneMatch;
        IfModifiedSince = request.Headers.IfModifiedSince;
        IfUnmodifiedSince = request.Headers.IfUnmodifiedSince;
    }

    public IfHeader? If { get; }
    public StringValues IfMatch { get; }
    public StringValues IfNoneMatch { get; }
    public StringValues IfModifiedSince { get; }
    public StringValues IfUnmodifiedSince { get; }
}
