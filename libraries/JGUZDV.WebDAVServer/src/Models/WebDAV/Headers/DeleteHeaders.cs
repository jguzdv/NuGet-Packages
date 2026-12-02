namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for DELETE.</summary>
public sealed class DeleteHeaders : ConditionalRequestHeaders
{
    /// <summary>Initializes DELETE headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
    public DeleteHeaders(HttpRequest request) : base(request)
    {
        ContentLength = request.ContentLength;
        if (request.Headers.TryGetValue("Depth", out var values))
        {
            if (values.Count != 1 || string.IsNullOrEmpty(values[0]) || !DepthHeaderParser.TryParse(values[0], out var depth))
            {
                throw new BadHttpRequestException("Invalid Depth header.");
            }

            Depth = depth;
        }
    }

    /// <summary>Gets the requested deletion depth, if specified.</summary>
    public DepthHeader? Depth { get; }
    /// <summary>Gets the request content length, if known.</summary>
    public long? ContentLength { get; }
    /// <summary>Binds DELETE headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed DELETE headers.</returns>
    public static ValueTask<DeleteHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new DeleteHeaders(context.Request));
}
