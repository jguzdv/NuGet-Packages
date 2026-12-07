using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Implements the shared behavior for COPY and MOVE requests.</summary>
public sealed class TransferHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null, DistributedCacheWebDAVLockStore? lockStore = null)
{
    internal async Task<IResult> HandleAsync(WebDAVPath path, Stream body, CopyMoveHeaders headers, TransferType transferType, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (transferType is not (TransferType.Copy or TransferType.Move))
        {
            throw new ArgumentOutOfRangeException(nameof(transferType));
        }

        if (headers.DestinationPath is not { } destination)
        {
            return Results.BadRequest();
        }

        if (headers.Depth is DepthHeader.One || (transferType == TransferType.Move && headers.Depth is DepthHeader.Zero))
        {
            return Results.BadRequest();
        }

        var validation = await ResourceOperations.ValidateAsync(body, headers.ContentLength, headers, token, locks is not null);
        if (validation is not null)
        {
            return validation;
        }
        if (locks is not null)
        {
            validation = await locks.ValidateAsync(path, headers, token, recursive: transferType == TransferType.Move,
                destination: destination, protectSource: transferType == TransferType.Move);
            if (validation is not null)
            {
                return validation;
            }
        }

        var source = path.Value;
        var target = destination.Value;
        if (PropertySidecar.IsReserved(target))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (source.Length == 0 || target.Length == 0 || source == target ||
            target.StartsWith(source + "/", StringComparison.Ordinal) || source.StartsWith(target + "/", StringComparison.Ordinal))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var sourceInfo = provider.GetFileInfo(source);
        var sourceDirectory = ResourceOperations.IsCollection(provider, source);
        if (!sourceInfo.Exists && !sourceDirectory)
        {
            return Results.NotFound();
        }

        if (!provider.GetDirectoryContents(destination.Parent?.Value ?? string.Empty).Exists)
        {
            return Results.Conflict();
        }

        var exists = provider.GetFileInfo(target).Exists || ResourceOperations.IsCollection(provider, target);
        if (exists && headers.Overwrite == false)
        {
            return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
        }

        var sourceIdentity = lockStore is null ? null : provider.GetLockIdentity(source);
        var targetIdentity = lockStore is null ? null : provider.GetLockIdentity(target);
        try
        {
            var recursive = transferType == TransferType.Move || headers.Depth != DepthHeader.Zero;

            await ResourceOperations.CopyAsync(provider, source, target, recursive, headers.Overwrite != false, token);
            if (transferType == TransferType.Move)
            {
                ResourceOperations.DeleteTree(provider, source, token);
            }
        }
        catch (NotSupportedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (ResourceOperations.ResourceConflictException)
        {
            return Results.Conflict();
        }
        catch (DirectoryNotFoundException)
        {
            return Results.Conflict();
        }
        catch (FileNotFoundException)
        {
            return Results.Conflict();
        }
        if (exists && lockStore is not null && targetIdentity is not null)
        {
            await lockStore.RemoveRootedLocksAsync(targetIdentity, token);
        }

        if (transferType == TransferType.Move && lockStore is not null && sourceIdentity is not null)
        {
            await lockStore.RemoveRootedLocksAsync(sourceIdentity, token);
        }

        return Results.StatusCode(exists ? StatusCodes.Status204NoContent : StatusCodes.Status201Created);
    }
}
