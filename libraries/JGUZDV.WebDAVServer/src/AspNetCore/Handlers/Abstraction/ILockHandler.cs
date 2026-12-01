using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV LOCK requests; an empty request body is represented by null.</summary>
public interface ILockHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, LockInfo? request, CancellationToken cancellationToken);
}
