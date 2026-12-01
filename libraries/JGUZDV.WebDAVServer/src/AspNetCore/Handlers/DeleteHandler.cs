namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV DELETE requests.</summary>
public interface IDeleteHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>A placeholder for WebDAV DELETE support.</summary>
public sealed class DeleteHandler : IDeleteHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        return Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }
}
