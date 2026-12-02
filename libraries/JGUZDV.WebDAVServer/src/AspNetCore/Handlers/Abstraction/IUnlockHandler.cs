using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV UNLOCK requests.</summary>
public interface IUnlockHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken);
}
