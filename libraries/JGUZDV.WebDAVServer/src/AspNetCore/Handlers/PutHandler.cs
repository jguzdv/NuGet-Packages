using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Creates or replaces files in writable mounted providers.</summary>
public sealed class PutHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null) : IPutHandler
{
    /// <inheritdoc />
    public async Task<IResult> HandleAsync(WebDAVPath path, Stream body, PutHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var subpath = path.Value;
        var target = provider.GetFileInfo(subpath);
        var targetExists = target.Exists;

        if (target.IsDirectory || provider.GetDirectoryContents(subpath).Exists)
        {
            return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
        }

        if (!provider.GetDirectoryContents(path.Parent?.Value ?? string.Empty).Exists)
        {
            return Results.Conflict();
        }

        if (!HeaderParsing.ValidEntityTags(headers.IfMatch) || !HeaderParsing.ValidEntityTags(headers.IfNoneMatch))
        {
            return Results.BadRequest();
        }

        if (headers.ContentRange.Count > 0)
        {
            return Results.BadRequest();
        }

        if (headers.ContentEncoding.Count > 0)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (locks is not null)
        {
            var validation = await locks.ValidateAsync(path, headers, cancellationToken);
            if (validation is not null)
            {
                return validation;
            }
        }
        else if (headers.If is not null)
        {
            return Results.StatusCode(StatusCodes.Status501NotImplemented);
        }

        if (headers.IfMatch.Count > 0)
        {
            if (!targetExists)
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }

            if (headers.IfMatch.ToString().Trim() != "*")
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }
        }
        else if (targetExists && headers.IfUnmodifiedSince.Count == 1 &&
            HeaderUtilities.TryParseDate(headers.IfUnmodifiedSince[0], out var unmodifiedSince))
        {
            var lastModified = target.LastModified.ToUniversalTime();
            lastModified = lastModified.AddTicks(-(lastModified.Ticks % TimeSpan.TicksPerSecond));
            if (lastModified > unmodifiedSince)
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }
        }

        if (headers.IfNoneMatch.Count > 0 && targetExists)
        {
            if (headers.IfNoneMatch.ToString().Trim() == "*")
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }

            return Results.StatusCode(StatusCodes.Status501NotImplemented);
        }

        Stream stream;
        try
        {
            stream = provider.CreateWriteStream(subpath, targetExists ? FileMode.Truncate : FileMode.CreateNew);
        }
        catch (NotSupportedException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (DirectoryNotFoundException)
        {
            return Results.Conflict();
        }
        catch (FileNotFoundException)
        {
            return targetExists ? Results.Conflict() : Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        catch (IOException) when (!targetExists && (provider.GetFileInfo(subpath).Exists || provider.GetDirectoryContents(subpath).Exists))
        {
            return Results.Conflict();
        }

        await using (stream)
        {
            await body.CopyToAsync(stream, cancellationToken);
        }
        if (!targetExists)
        {
            PropertySidecar.Delete(provider, subpath, false);
        }

        return Results.StatusCode(targetExists ? StatusCodes.Status204NoContent : StatusCodes.Status201Created);
    }
}
