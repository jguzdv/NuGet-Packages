using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PROPFIND requests; an empty request body is represented by null.</summary>
public interface IPropFindHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropFind? request, CancellationToken cancellationToken);
}
