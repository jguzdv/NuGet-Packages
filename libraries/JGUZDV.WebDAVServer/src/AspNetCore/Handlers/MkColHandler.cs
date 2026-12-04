using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Creates collections in writable mounted providers.</summary>
public sealed class MkColHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null) : IMkColHandler
{
    /// <inheritdoc />
    public async Task<IResult> HandleAsync(WebDAVPath path, Stream body, MkColHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var subpath = path.Value;
        if (provider.GetFileInfo(subpath).Exists || provider.GetDirectoryContents(subpath).Exists)
        {
            return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
        }

        var parent = path.Parent?.Value ?? string.Empty;
        if (!provider.GetDirectoryContents(parent).Exists)
        {
            return Results.Conflict();
        }

        if (!HeaderParsing.ValidEntityTags(headers.IfMatch) || !HeaderParsing.ValidEntityTags(headers.IfNoneMatch))
        {
            return Results.BadRequest();
        }

        if (headers.IfMatch.Count > 0)
        {
            return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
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

        if (headers.ContentLength > 0)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (headers.ContentLength is null)
        {
            var buffer = new byte[1];
            if (await body.ReadAsync(buffer, cancellationToken) != 0)
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return provider.CreateDirectory(subpath) switch
        {
            DirectoryCreationResult.Created => Results.StatusCode(StatusCodes.Status201Created),
            DirectoryCreationResult.AlreadyExists => Results.StatusCode(StatusCodes.Status405MethodNotAllowed),
            DirectoryCreationResult.ParentNotFound => Results.Conflict(),
            DirectoryCreationResult.Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden),
            _ => throw new InvalidOperationException("Unknown directory creation result.")
        };
    }
}
