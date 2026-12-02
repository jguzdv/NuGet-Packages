using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PUT requests.</summary>
public interface IPutHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, PutHeaders headers, CancellationToken cancellationToken);
}
