namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV OPTIONS requests.</summary>
public interface IOptionsHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}
