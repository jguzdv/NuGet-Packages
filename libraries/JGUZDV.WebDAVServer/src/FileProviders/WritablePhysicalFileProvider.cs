using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>
/// A physical file provider that also supports creating and replacing files.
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
}
