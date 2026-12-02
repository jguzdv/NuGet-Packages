using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;
using Microsoft.AspNetCore.StaticFiles;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles GET and HEAD using files from the configured WebDAV provider.</summary>
public sealed class GetHandler(WebDAVFileProvider provider) : IGetHandler, IHeadHandler
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    /// <summary>Returns the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed GET request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the GET request.</returns>
    public Task<IResult> HandleAsync(WebDAVPath path, GetHeaders headers, CancellationToken cancellationToken)
        => HandleAsync(path, cancellationToken);

    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, HeadHeaders headers, CancellationToken cancellationToken)
        => HandleAsync(path, cancellationToken);

    private Task<IResult> HandleAsync(WebDAVPath path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CreateResult(provider, path));
    }

    internal static string ContentType(string name) =>
        ContentTypes.TryGetContentType(name, out var type) ? type : "application/octet-stream";

    internal static IResult CreateResult(WebDAVFileProvider provider, WebDAVPath path)
    {
        var file = provider.GetFileInfo(path.Value);
        if (!file.Exists || file.IsDirectory)
        {
            return Results.NotFound();
        }

        return Results.Stream(file.CreateReadStream(), ContentType(file.Name),
            lastModified: file.LastModified, enableRangeProcessing: true);
    }
}
