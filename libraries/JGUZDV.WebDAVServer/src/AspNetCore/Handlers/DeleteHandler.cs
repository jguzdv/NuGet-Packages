using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Deletes resources from writable providers.</summary>
public sealed class DeleteHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null, DistributedCacheWebDAVLockStore? lockStore = null) : IDeleteHandler
{
    /// <summary>Deletes the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="body">The request body.</param>
    /// <param name="headers">The parsed DELETE request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the DELETE request.</returns>
    public async Task<IResult> HandleAsync(WebDAVPath path, Stream body, DeleteHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (headers.Depth is not null and not DepthHeader.Infinity)
        {
            return Results.BadRequest();
        }

        var validation = await ResourceOperations.ValidateAsync(body, headers.ContentLength, headers, cancellationToken, locks is not null);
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

        if (locks is not null)
        {
            validation = await locks.ValidateAsync(path, headers, cancellationToken, recursive: true);
            if (validation is not null)
            {
                return validation;
            }
        }
        var identity = lockStore is null ? null : provider.GetLockIdentity(path.Value);
        try
        {
            ResourceOperations.DeleteTree(provider, path.Value, cancellationToken);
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
        if (lockStore is not null && identity is not null)
        {
            await lockStore.RemoveRootedLocksAsync(identity, cancellationToken);
        }

        return Results.NoContent();
    }
}
