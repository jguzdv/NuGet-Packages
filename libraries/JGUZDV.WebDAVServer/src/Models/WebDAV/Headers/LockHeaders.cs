namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for LOCK.</summary>
public sealed class LockHeaders : ConditionalRequestHeaders
{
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

    public DepthHeader? Depth { get; }
    public TimeoutHeader? Timeout { get; }
    public static ValueTask<LockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new LockHeaders(context.Request));
}
