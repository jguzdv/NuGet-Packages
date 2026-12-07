using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>
/// A physical file provider that also supports creating files and directories.
/// </summary>
public sealed class WritablePhysicalFileProvider : PhysicalFileProvider, IWritableFileProvider
{
    /// <summary>
    /// Creates a writable provider rooted at an existing physical directory.
    /// </summary>
    public WritablePhysicalFileProvider(string root) : base(root)
    {
    }

    /// <inheritdoc />
    public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew)
    {
        var fileInfo = GetFileInfo(subpath);

        if (fileInfo is NotFoundFileInfo || fileInfo.PhysicalPath is null)
        {
            throw new FileNotFoundException("The file does not exist.", subpath);
        }

        if (fileInfo.IsDirectory)
        {
            throw new IOException("A directory cannot be created as a file.");
        }

        if (fileInfo.Exists && fileMode == FileMode.CreateNew)
        {
            throw new IOException("The file already exists.");
        }

        return new FileStream(fileInfo.PhysicalPath, fileMode, FileAccess.Write, FileShare.None);
    }

    /// <inheritdoc />
    public void Delete(string subpath)
    {
        if (!VirtualPath.TryNormalize(subpath, out var path))
        {
            throw new ArgumentException("The path is invalid.", nameof(subpath));
        }

        if (path.Length == 0)
        {
            throw new NotSupportedException("The provider root cannot be deleted.");
        }

        var info = GetFileInfo(subpath);
        if (info.PhysicalPath is null)
        {
            throw new FileNotFoundException("The resource does not exist.", subpath);
        }

        if (info.IsDirectory || GetDirectoryContents(subpath).Exists)
        {
            Directory.Delete(info.PhysicalPath, recursive: false);
        }
        else if (info.Exists)
        {
            File.Delete(info.PhysicalPath);
        }
        else
        {
            throw new FileNotFoundException("The resource does not exist.", subpath);
        }
    }

    /// <inheritdoc />
    public DirectoryCreationResult CreateDirectory(string subpath)
    {
        var target = GetFileInfo(subpath);
        if (target.Exists || target.IsDirectory || GetDirectoryContents(subpath).Exists)
        {
            return DirectoryCreationResult.AlreadyExists;
        }

        if (target.PhysicalPath is null)
        {
            return DirectoryCreationResult.Forbidden;
        }

        var separator = subpath.LastIndexOf('/');
        var parentPath = separator < 0 ? string.Empty : subpath[..separator];

        if (!GetDirectoryContents(parentPath).Exists)
        {
            return DirectoryCreationResult.ParentNotFound;
        }

        try
        {
            Directory.CreateDirectory(target.PhysicalPath);
            return DirectoryCreationResult.Created;
        }
        catch (UnauthorizedAccessException)
        {
            return DirectoryCreationResult.Forbidden;
        }
        catch (DirectoryNotFoundException)
        {
            return DirectoryCreationResult.ParentNotFound;
        }
        catch (IOException) when (GetFileInfo(subpath).Exists || GetDirectoryContents(subpath).Exists)
        {
            return DirectoryCreationResult.AlreadyExists;
        }
    }
}
