using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Conditional headers shared by WebDAV requests.</summary>
public abstract class ConditionalRequestHeaders
{
    /// <summary>Initializes the shared conditional headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
    protected ConditionalRequestHeaders(HttpRequest request)
    {
        _request = request;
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

    private readonly HttpRequest _request;

    internal string ResourceHref => _request.PathBase.ToUriComponent() + _request.Path.ToUriComponent();

    internal AspNetCore.WebDAVPath? ResolveResourceTag(Uri resource)
    {
        if (!Uri.TryCreate($"{_request.Scheme}://{_request.Host}{ResourceHref}", UriKind.Absolute, out var requestUri))
        {
            return null;
        }
        var absolute = resource.IsAbsoluteUri ? resource : new Uri(requestUri, resource);
        return AspNetCore.WebDAVDestination.Resolve(_request.HttpContext, absolute.AbsoluteUri);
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
