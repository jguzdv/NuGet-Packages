using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV UNLOCK requests.</summary>
public interface IUnlockHandler
{
    /// <summary>Removes the lock identified by the request headers from the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed UNLOCK request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the UNLOCK request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken);
}
