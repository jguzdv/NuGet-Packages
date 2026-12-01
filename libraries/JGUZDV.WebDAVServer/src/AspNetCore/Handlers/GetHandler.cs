using JGUZDV.WebDAVServer.FileProviders;
using Microsoft.AspNetCore.StaticFiles;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV GET requests.</summary>
public interface IGetHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken);
}

/// <summary>Handles GET and HEAD using files from the configured WebDAV provider.</summary>
public sealed class GetHandler(WebDAVFileProvider provider) : IGetHandler, IHeadHandler
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateResult(provider, path));
    }

    internal static string ContentType(string name) =>
        ContentTypes.TryGetContentType(name, out var type) ? type : "application/octet-stream";

    internal static IResult CreateResult(WebDAVFileProvider provider, WebDAVPath? path)
    {
        var file = provider.GetFileInfo(path?.Value ?? string.Empty);
        if (!file.Exists || file.IsDirectory)
            return Results.NotFound();

        return Results.Stream(file.CreateReadStream(), ContentType(file.Name),
            lastModified: file.LastModified, enableRangeProcessing: true);
    }
}
