using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PUT requests.</summary>
public interface IPutHandler
{
    /// <summary>Creates or replaces the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="body">The request body containing the resource content.</param>
    /// <param name="headers">The parsed PUT request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the PUT request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, PutHeaders headers, CancellationToken cancellationToken);
}
