namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV COPY requests.</summary>
public interface ICopyHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV COPY support.</summary>
public sealed class CopyHandler : ICopyHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
