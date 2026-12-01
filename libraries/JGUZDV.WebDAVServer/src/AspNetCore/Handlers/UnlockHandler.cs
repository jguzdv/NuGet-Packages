using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>A placeholder for WebDAV UNLOCK support.</summary>
public sealed class UnlockHandler : IUnlockHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
