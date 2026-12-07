using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MOVE requests.</summary>
public interface IMoveHandler
{
    /// <summary>Moves the resource at the specified path to the destination in the request headers.</summary>
    /// <param name="path">The decoded source path.</param>
    /// <param name="body">The request body.</param>
    /// <param name="headers">The parsed MOVE request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the MOVE request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, MoveHeaders headers, CancellationToken cancellationToken);
}
