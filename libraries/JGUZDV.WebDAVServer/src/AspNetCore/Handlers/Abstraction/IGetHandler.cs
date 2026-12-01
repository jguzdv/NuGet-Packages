using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV GET requests.</summary>
public interface IGetHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, GetHeaders headers, CancellationToken cancellationToken);
}
