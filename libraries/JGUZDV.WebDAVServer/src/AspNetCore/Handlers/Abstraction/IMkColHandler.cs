using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MKCOL requests.</summary>
public interface IMkColHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, MkColHeaders headers, CancellationToken cancellationToken);
}
