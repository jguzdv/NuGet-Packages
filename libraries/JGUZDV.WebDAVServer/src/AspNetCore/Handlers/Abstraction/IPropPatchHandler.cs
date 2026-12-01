using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PROPPATCH requests.</summary>
public interface IPropPatchHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropertyUpdate request, CancellationToken cancellationToken);
}
