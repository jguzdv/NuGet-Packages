using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>A placeholder for WebDAV UNLOCK support.</summary>
public sealed class UnlockHandler : IUnlockHandler
{
    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
