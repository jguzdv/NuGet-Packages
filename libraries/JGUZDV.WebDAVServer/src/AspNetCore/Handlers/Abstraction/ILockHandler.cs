using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV LOCK requests; an empty request body is represented by null.</summary>
public interface ILockHandler
{
    /// <summary>Applies or refreshes a lock on the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="request">The optional lock information body.</param>
    /// <param name="headers">The parsed LOCK request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the LOCK request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, LockInfo? request, LockHeaders headers, CancellationToken cancellationToken);
}
