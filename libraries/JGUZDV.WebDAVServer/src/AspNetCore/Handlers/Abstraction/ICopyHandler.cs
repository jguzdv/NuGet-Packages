using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV COPY requests.</summary>
public interface ICopyHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CopyHeaders headers, CancellationToken cancellationToken);
}
