using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Forwards WebDAV file access to the configured mounted provider.</summary>
public sealed class WebDAVFileProvider : IFileProvider, IWritableFileProvider
{
    private readonly MountedFileProvider _provider;

    /// <summary>Creates a forwarding view of the mounted provider.</summary>
    public WebDAVFileProvider(MountedFileProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
    }

    /// <inheritdoc />
    public IFileInfo GetFileInfo(string subpath) => _provider.GetFileInfo(subpath);

    /// <inheritdoc />
    public IDirectoryContents GetDirectoryContents(string subpath) => _provider.GetDirectoryContents(subpath);

    /// <inheritdoc />
    public IChangeToken Watch(string filter) => _provider.Watch(filter);

    internal string? GetLockIdentity(string subpath)
    {
        var physical = _provider.GetFileInfo(subpath).PhysicalPath;
        if (physical is null || !Path.IsPathFullyQualified(physical))
        {
            return null;
        }
        try
        {
            return "physical:" + Path.GetFullPath(physical).Replace('\\', '/').TrimEnd('/');
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew) => _provider.CreateWriteStream(subpath, fileMode);

    /// <inheritdoc />
    public DirectoryCreationResult CreateDirectory(string subpath) => _provider.CreateDirectory(subpath);

    /// <inheritdoc />
    public void Delete(string subpath) => _provider.Delete(subpath);
}
