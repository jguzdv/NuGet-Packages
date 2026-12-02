using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV HEAD requests.</summary>
public interface IHeadHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, HeadHeaders headers, CancellationToken cancellationToken);
}
