using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>A placeholder for WebDAV PROPPATCH support.</summary>
public sealed class PropPatchHandler : IPropPatchHandler
{
    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
