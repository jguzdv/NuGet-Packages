using System.Collections;

using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

internal sealed class PhysicalWebDAVFileInfo(IFileInfo inner) : IFileInfo, IWebDAVProperties
{
    private readonly Lazy<FileSystemInfo?> _fileSystemInfo = new(() => GetFileSystemInfo(inner));

    public bool Exists => inner.Exists;
    public long Length => inner.Length;
    public string? PhysicalPath => inner.PhysicalPath;
    public string Name => inner.Name;
    public DateTimeOffset LastModified => inner.LastModified;
    public bool IsDirectory => inner.IsDirectory;
    public Stream CreateReadStream() => inner.CreateReadStream();
    public DateTimeOffset? CreationDate => _fileSystemInfo.Value?.CreationTimeUtc;
    public DateTimeOffset? LastAccessTime => _fileSystemInfo.Value?.LastAccessTimeUtc;
    public DateTimeOffset? LastWriteTime => _fileSystemInfo.Value?.LastWriteTimeUtc;
    public FileAttributes? Attributes => _fileSystemInfo.Value?.Attributes;

    private static FileSystemInfo? GetFileSystemInfo(IFileInfo inner)
    {
        if (!inner.Exists || inner.PhysicalPath is not { } path)
        {
            return null;
        }

        FileSystemInfo info = inner.IsDirectory ? new DirectoryInfo(path) : new FileInfo(path);
        info.Refresh();
        if (!info.Exists)
        {
            throw new FileNotFoundException("The resource no longer exists.", path);
        }
        return info;
    }

    internal static IFileInfo Wrap(IFileProvider? provider, IFileInfo info) =>
        provider is PhysicalFileProvider && info is not IWebDAVProperties ? new PhysicalWebDAVFileInfo(info) : info;

    internal static IDirectoryContents Wrap(IFileProvider? provider, IDirectoryContents contents) =>
        provider is PhysicalFileProvider ? new PhysicalDirectoryContents(contents) : contents;

    private sealed class PhysicalDirectoryContents(IDirectoryContents inner) : IDirectoryContents
    {
        public bool Exists => inner.Exists;
        public IEnumerator<IFileInfo> GetEnumerator() => inner.Select(info => info is IWebDAVProperties ? info : new PhysicalWebDAVFileInfo(info)).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
