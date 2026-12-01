using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;
using Microsoft.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Creates collections in writable mounted providers.</summary>
public sealed class MkColHandler(WebDAVFileProvider provider) : IMkColHandler
{
    public async Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, MkColHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var subpath = path?.Value ?? string.Empty;
        if (provider.GetFileInfo(subpath).Exists || provider.GetDirectoryContents(subpath).Exists)
        {
            return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
        }

        var separator = subpath.LastIndexOf('/');
        var parent = separator < 0 ? string.Empty : subpath[..separator];
        if (!provider.GetDirectoryContents(parent).Exists)
        {
            return Results.Conflict();
        }

        if (!ValidEntityTags(headers.IfMatch) || !ValidEntityTags(headers.IfNoneMatch))
        {
            return Results.BadRequest();
        }

        if (headers.IfMatch.Count > 0)
        {
            return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
        }

        if (headers.If is not null)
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
            if (await context.Request.Body.ReadAsync(buffer, cancellationToken) != 0)
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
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

    private static bool ValidEntityTags(Microsoft.Extensions.Primitives.StringValues values)
    {
        if (values.Count == 0)
            return true;
        if (values.Any(value => value is null))
            return false;
        return EntityTagHeaderValue.TryParseStrictList(values.Select(value => value!).ToArray(), out var tags) && tags is { Count: > 0 } &&
            (tags.Count == 1 || tags.All(tag => tag.Tag != "*"));
    }
}
