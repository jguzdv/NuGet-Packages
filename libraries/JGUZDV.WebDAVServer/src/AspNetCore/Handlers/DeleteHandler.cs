using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Deletes resources from writable providers.</summary>
public sealed class DeleteHandler(WebDAVFileProvider provider) : IDeleteHandler
{
    public async Task<IResult> HandleAsync(WebDAVPath path, Stream body, DeleteHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (headers.Depth is not null and not DepthHeader.Infinity)
        {
            return Results.BadRequest();
        }

        var validation = await ResourceOperations.ValidateAsync(body, headers.ContentLength, headers, cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        if (path.Value.Length == 0)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (!provider.GetFileInfo(path.Value).Exists && !ResourceOperations.IsCollection(provider, path.Value))
        {
            return Results.NotFound();
        }

        try
        {
            ResourceOperations.DeleteTree(provider, path.Value, cancellationToken);
            return Results.NoContent();
        }
        catch (NotSupportedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (FileNotFoundException)
        {
            return Results.NotFound();
        }
        catch (DirectoryNotFoundException)
        {
            return Results.NotFound();
        }
    }
}
