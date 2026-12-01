using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV LOCK requests; an empty request body is represented by null.</summary>
public interface ILockHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, LockInfo? request, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV LOCK support.</summary>
public sealed class LockHandler : ILockHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, LockInfo? request, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
