namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PROPFIND.</summary>
public sealed class PropFindHeaders : ConditionalRequestHeaders
{
    public PropFindHeaders(HttpRequest request) : base(request)
    {
        if (!DepthHeaderParser.TryParse(request.Headers["Depth"].ToString(), out var depth))
        {
            throw new BadHttpRequestException("Invalid Depth header.");
        }

        Depth = depth;
        RequestHref = (request.PathBase + request.Path).ToUriComponent();
    }

    public DepthHeader Depth { get; }
    public string RequestHref { get; }
    public static ValueTask<PropFindHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropFindHeaders(context.Request));
}
