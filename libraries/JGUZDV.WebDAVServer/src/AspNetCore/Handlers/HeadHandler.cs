using JGUZDV.WebDAVServer.FileProviders;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV HEAD requests.</summary>
public interface IHeadHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>Returns file metadata from the configured WebDAV provider.</summary>
public sealed class HeadHandler(WebDAVFileProvider provider) : IHeadHandler
{
    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetHandler.CreateResult(provider, path));
    }
}
