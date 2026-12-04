using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV DELETE requests.</summary>
public interface IDeleteHandler
{
    /// <summary>Deletes the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="body">The request body.</param>
    /// <param name="headers">The parsed DELETE request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the DELETE request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, DeleteHeaders headers, CancellationToken cancellationToken);
}
