using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

internal static class ResourceOperations
{
    internal static async Task<IResult?> ValidateAsync(Stream body, long? contentLength, ConditionalRequestHeaders headers, CancellationToken token, bool handlesIf = false)
    {
        if (!HeaderParsing.ValidEntityTags(headers.IfMatch) || !HeaderParsing.ValidEntityTags(headers.IfNoneMatch))
        {
            return Results.BadRequest();
        }

        if ((!handlesIf && headers.If is not null) || headers.IfMatch.Count > 0 || headers.IfNoneMatch.Count > 0 || headers.IfUnmodifiedSince.Count > 0)
        {
            return Results.StatusCode(StatusCodes.Status501NotImplemented);
        }

        if (contentLength > 0)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        if (contentLength is null)
        {
            var buffer = new byte[1];
            if (await body.ReadAsync(buffer, token) != 0)
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }
        }
        return null;
    }

    internal static bool IsCollection(WebDAVFileProvider provider, string path) =>
        provider.GetFileInfo(path).IsDirectory || provider.GetDirectoryContents(path).Exists;

    internal static async Task CopyAsync(WebDAVFileProvider provider, string source, string destination, bool recursive, bool overwrite, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var sourceInfo = provider.GetFileInfo(source);
        var destinationInfo = provider.GetFileInfo(destination);

        var sourceDirectory = IsCollection(provider, source);
        if (sourceInfo.PhysicalPath is not null && destinationInfo.PhysicalPath is not null)
        {
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var sourcePhysical = Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceInfo.PhysicalPath));
            var destinationPhysical = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationInfo.PhysicalPath));

            if (string.Equals(sourcePhysical, destinationPhysical, comparison) ||
                (sourceDirectory && (destinationPhysical.StartsWith(sourcePhysical + Path.DirectorySeparatorChar, comparison) ||
                    sourcePhysical.StartsWith(destinationPhysical + Path.DirectorySeparatorChar, comparison))))
            {
                throw new ResourceConflictException();
            }
        }
        var destinationDirectory = IsCollection(provider, destination);
        if (destinationInfo.Exists || destinationDirectory)
        {
            if (!overwrite)
            {
                throw new ResourceConflictException();
            }

            DeleteTree(provider, destination, token);
            destinationInfo = provider.GetFileInfo(destination);
            destinationDirectory = IsCollection(provider, destination);
        }

        if (!sourceDirectory)
        {
            await using var input = sourceInfo.CreateReadStream();
            await using var output = provider.CreateWriteStream(destination, destinationInfo.Exists ? FileMode.Truncate : FileMode.CreateNew);
            await input.CopyToAsync(output, token);
            await PropertySidecar.CopyAsync(provider, source, false, destination, false, token);

            return;
        }

        if (!destinationDirectory)
        {
            var result = provider.CreateDirectory(destination);
            if (result == DirectoryCreationResult.Forbidden)
            {
                throw new NotSupportedException("The destination is not writable.");
            }

            if (result != DirectoryCreationResult.Created)
            {
                throw new ResourceConflictException();
            }
        }
        await PropertySidecar.CopyAsync(provider, source, true, destination, true, token);
        if (!recursive)
        {
            return;
        }

        var children = provider.GetDirectoryContents(source);
        if (!children.Exists)
        {
            throw new DirectoryNotFoundException(source);
        }

        foreach (var child in children)
        {
            if (PropertySidecar.IsReserved(child.Name))
            {
                continue;
            }

            await CopyAsync(provider, source + "/" + child.Name, destination + "/" + child.Name, true, overwrite, token);
        }
    }

    internal static void DeleteTree(WebDAVFileProvider provider, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var directory = IsCollection(provider, path);
        if (directory)
        {
            var children = provider.GetDirectoryContents(path);
            if (!children.Exists)
            {
                throw new DirectoryNotFoundException(path);
            }

            foreach (var child in children)
            {
                if (PropertySidecar.IsReserved(child.Name))
                {
                    continue;
                }

                DeleteTree(provider, path + "/" + child.Name, token);
            }
            foreach (var child in provider.GetDirectoryContents(path))
            {
                if (PropertySidecar.IsReserved(child.Name))
                {
                    DeleteTree(provider, path + "/" + child.Name, token);
                }
            }
        }
        PropertySidecar.Delete(provider, path, directory);
        provider.Delete(path);
    }

    internal sealed class ResourceConflictException : Exception;
}
