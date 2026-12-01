using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>A placeholder for WebDAV OPTIONS support.</summary>
public sealed class OptionsHandler : IOptionsHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, OptionsHeaders headers, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
