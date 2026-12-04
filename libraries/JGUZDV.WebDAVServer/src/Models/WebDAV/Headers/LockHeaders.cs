namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for LOCK.</summary>
public sealed class LockHeaders : ConditionalRequestHeaders
{
    /// <summary>Initializes LOCK headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
    public LockHeaders(HttpRequest request) : base(request)
    {
        Depth = HeaderParsing.OptionalDepth(request);
        if (request.Headers.TryGetValue("Timeout", out var values))
        {
            if (!TimeoutHeader.TryParse(values, out var timeout))
            {
                throw new BadHttpRequestException("Invalid Timeout header.");
            }

            Timeout = timeout;
        }
    }

    /// <summary>Gets the requested lock depth, if specified.</summary>
    public DepthHeader? Depth { get; }
    /// <summary>Gets the ordered timeout preferences, if supplied.</summary>
    public TimeoutHeader? Timeout { get; }
    /// <summary>Binds LOCK headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed LOCK headers.</returns>
    public static ValueTask<LockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new LockHeaders(context.Request));
}
