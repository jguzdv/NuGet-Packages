using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV OPTIONS requests.</summary>
public interface IOptionsHandler
{
    Task<IResult> HandleAsync(WebDAVPath path, OptionsHeaders headers, CancellationToken cancellationToken);
}
