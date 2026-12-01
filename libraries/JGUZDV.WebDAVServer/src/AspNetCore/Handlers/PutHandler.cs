namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV PUT requests.</summary>
public interface IPutHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV PUT support.</summary>
public sealed class PutHandler : IPutHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
