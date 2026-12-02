using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MOVE requests.</summary>
public interface IMoveHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, MoveHeaders headers, CancellationToken cancellationToken);
}
