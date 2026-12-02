namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for DELETE.</summary>
public sealed class DeleteHeaders : ConditionalRequestHeaders
{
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

    public DepthHeader? Depth { get; }
    public long? ContentLength { get; }
    public static ValueTask<DeleteHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new DeleteHeaders(context.Request));
}
