using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MKCOL requests.</summary>
public interface IMkColHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, MkColHeaders headers, CancellationToken cancellationToken);
}
