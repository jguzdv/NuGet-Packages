using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV PROPPATCH requests.</summary>
public interface IPropPatchHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropertyUpdate request, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV PROPPATCH support.</summary>
public sealed class PropPatchHandler : IPropPatchHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropertyUpdate request, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
