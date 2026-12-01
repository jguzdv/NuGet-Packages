using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PUT requests.</summary>
public interface IPutHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PutHeaders headers, CancellationToken cancellationToken);
}
