namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PROPFIND.</summary>
public sealed class PropFindHeaders : ConditionalRequestHeaders
{
    public PropFindHeaders(HttpRequest request) : base(request)
    {
        if (!DepthHeaderParser.TryParse(request.Headers["Depth"].ToString(), out var depth))
            throw new BadHttpRequestException("Invalid Depth header.");
        Depth = depth;
    }

    public DepthHeader Depth { get; }
    public static ValueTask<PropFindHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropFindHeaders(context.Request));
}
