using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV DELETE requests.</summary>
public interface IDeleteHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, DeleteHeaders headers, CancellationToken cancellationToken);
}
