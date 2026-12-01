using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV DELETE requests.</summary>
public interface IDeleteHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, DeleteHeaders headers, CancellationToken cancellationToken);
}
