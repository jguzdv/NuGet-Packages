namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PROPFIND.</summary>
public sealed class PropFindHeaders : ConditionalRequestHeaders
{
    /// <summary>Initializes PROPFIND headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers and URI are read.</param>
    public PropFindHeaders(HttpRequest request) : base(request)
    {
        if (!DepthHeaderParser.TryParse(request.Headers["Depth"].ToString(), out var depth))
        {
            throw new BadHttpRequestException("Invalid Depth header.");
        }

        Depth = depth;
        RequestHref = (request.PathBase + request.Path).ToUriComponent();
    }

    /// <summary>Gets the requested PROPFIND depth.</summary>
    public DepthHeader Depth { get; }
    /// <summary>Gets the request URI path in escaped form.</summary>
    public string RequestHref { get; }
    /// <summary>Binds PROPFIND headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed PROPFIND headers.</returns>
    public static ValueTask<PropFindHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropFindHeaders(context.Request));
}
