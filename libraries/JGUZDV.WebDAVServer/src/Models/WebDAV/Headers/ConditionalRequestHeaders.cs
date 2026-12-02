using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Conditional headers shared by WebDAV requests.</summary>
public abstract class ConditionalRequestHeaders
{
    /// <summary>Initializes the shared conditional headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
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

    /// <summary>Gets the parsed WebDAV If header, if present.</summary>
    public IfHeader? If { get; }
    /// <summary>Gets the If-Match header values.</summary>
    public StringValues IfMatch { get; }
    /// <summary>Gets the If-None-Match header values.</summary>
    public StringValues IfNoneMatch { get; }
    /// <summary>Gets the If-Modified-Since header values.</summary>
    public StringValues IfModifiedSince { get; }
    /// <summary>Gets the If-Unmodified-Since header values.</summary>
    public StringValues IfUnmodifiedSince { get; }
}
