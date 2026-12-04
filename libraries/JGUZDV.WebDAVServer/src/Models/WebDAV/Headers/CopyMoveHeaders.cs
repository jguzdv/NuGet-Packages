using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers shared by COPY and MOVE.</summary>
public abstract class CopyMoveHeaders : ConditionalRequestHeaders
{
    /// <summary>Initializes the shared COPY and MOVE headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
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

    /// <summary>Gets the Destination header values.</summary>
    public StringValues Destination { get; }
    /// <summary>Gets whether an existing destination may be overwritten.</summary>
    public bool? Overwrite { get; }
    /// <summary>Gets the requested operation depth, if specified.</summary>
    public DepthHeader? Depth { get; }
    /// <summary>Gets the request content length, if known.</summary>
    public long? ContentLength { get; }
    /// <summary>Gets the parsed destination path, if the header identifies a valid destination.</summary>
    public JGUZDV.WebDAVServer.AspNetCore.WebDAVPath? DestinationPath { get; }
}
