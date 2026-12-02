using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers shared by COPY and MOVE.</summary>
public abstract class CopyMoveHeaders : ConditionalRequestHeaders
{
    protected CopyMoveHeaders(HttpRequest request) : base(request)
    {
        Destination = request.Headers["Destination"];
        ContentLength = request.ContentLength;
        DestinationPath = JGUZDV.WebDAVServer.AspNetCore.WebDAVDestination.Resolve(request.HttpContext, Destination);
        if (request.Headers.TryGetValue("Overwrite", out var overwrite))
        {
            Overwrite = overwrite.ToString() switch
            {
                "T" => true,
                "F" => false,
                _ => throw new BadHttpRequestException("Invalid Overwrite header.")
            };
        }
        Depth = HeaderParsing.OptionalDepth(request);
    }

    public StringValues Destination { get; }
    public bool? Overwrite { get; }
    public DepthHeader? Depth { get; }
    public long? ContentLength { get; }
    public JGUZDV.WebDAVServer.AspNetCore.WebDAVPath? DestinationPath { get; }
}
