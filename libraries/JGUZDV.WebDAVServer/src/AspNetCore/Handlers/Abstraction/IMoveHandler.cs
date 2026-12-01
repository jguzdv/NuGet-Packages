using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MOVE requests.</summary>
public interface IMoveHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, MoveHeaders headers, CancellationToken cancellationToken);
}
