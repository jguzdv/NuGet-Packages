namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV MOVE requests.</summary>
public interface IMoveHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV MOVE support.</summary>
public sealed class MoveHandler : IMoveHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
