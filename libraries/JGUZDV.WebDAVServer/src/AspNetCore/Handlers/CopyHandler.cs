using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>A placeholder for WebDAV COPY support.</summary>
public sealed class CopyHandler : ICopyHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CopyHeaders headers, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
