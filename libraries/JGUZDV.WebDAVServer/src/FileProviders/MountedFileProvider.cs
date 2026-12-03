using System.Collections;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>A view of mounted providers and virtual directories.</summary>
public sealed class MountedFileProvider : IFileProvider, IWritableFileProvider, IDisposable
{
    private readonly Dictionary<string, Func<IServiceProvider?, IFileProvider>> _mounts;
    private readonly Dictionary<string, IFileProvider> _providers = new(StringComparer.Ordinal);
    private readonly object _sync = new();
    private readonly IServiceProvider? _serviceProvider;
    private bool _disposed;

    internal MountedFileProvider(
        Dictionary<string, Func<IServiceProvider?, IFileProvider>> mounts,
        IServiceProvider? serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _mounts = mounts;
    }

    /// <inheritdoc />
    public IFileInfo GetFileInfo(string subpath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!VirtualPath.TryNormalize(subpath, out var path))
        {
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        if (path.Length == 0 || _mounts.ContainsKey(path))
        {
            return new VirtualDirectoryInfo(path);
        }

        var (provider, relativePath) = FindMount(path);
        if (provider is null)
        {
            return new NotFoundFileInfo(path);
        }

        var info = provider.GetFileInfo(relativePath);
        if (info.Exists || relativePath.Length == 0 || !provider.GetDirectoryContents(relativePath).Exists)
        {
            return PhysicalWebDAVFileInfo.Wrap(provider, info);
        }

        var separator = relativePath.LastIndexOf('/');
        var parent = separator < 0 ? string.Empty : relativePath[..separator];
        var name = relativePath[(separator + 1)..];
        var entry = provider.GetDirectoryContents(parent)
            .FirstOrDefault(entry => entry.IsDirectory && string.Equals(entry.Name, name, StringComparison.Ordinal)) ?? info;
        return PhysicalWebDAVFileInfo.Wrap(provider, entry);
    }

    /// <inheritdoc />
    public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!VirtualPath.TryNormalize(subpath, out var path) || path.Length == 0)
        {
            throw new ArgumentException("The file path is invalid.", nameof(subpath));
        }

        if (_mounts.ContainsKey(path))
        {
            throw new IOException("A directory cannot be created as a file.");
        }

        var (provider, relativePath) = FindMount(path);
        if (provider is not IWritableFileProvider writableProvider)
        {
            throw new NotSupportedException($"The mounted provider for '{path}' does not support writes.");
        }

        return writableProvider.CreateWriteStream(relativePath, fileMode);
    }

    /// <inheritdoc />
    public DirectoryCreationResult CreateDirectory(string subpath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!VirtualPath.TryNormalize(subpath, out var path))
        {
            throw new ArgumentException("The directory path is invalid.", nameof(subpath));
        }

        if (path.Length == 0 || _mounts.ContainsKey(path))
        {
            return DirectoryCreationResult.AlreadyExists;
        }

        var (provider, relativePath) = FindMount(path);
        if (provider is not IWritableFileProvider writable)
        {
            return DirectoryCreationResult.Forbidden;
        }

        return writable.CreateDirectory(relativePath);
    }

    /// <inheritdoc />
    public void Delete(string subpath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!VirtualPath.TryNormalize(subpath, out var path) || path.Length == 0)
        {
            throw new ArgumentException("The path is invalid.", nameof(subpath));
        }

        if (_mounts.ContainsKey(path))
        {
            throw new NotSupportedException("Virtual directories and mount points cannot be deleted.");
        }

        var (provider, relativePath) = FindMount(path);
        if (provider is not IWritableFileProvider writable)
        {
            throw new NotSupportedException($"The mounted provider for '{path}' does not support deletion.");
        }

        writable.Delete(relativePath);
    }

    /// <inheritdoc />
    public IDirectoryContents GetDirectoryContents(string subpath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!VirtualPath.TryNormalize(subpath, out var path))
        {
            return NotFoundDirectoryContents.Singleton;
        }

        var (provider, relativePath) = FindMount(path);
        var contents = provider?.GetDirectoryContents(relativePath);
        var backing = contents is null ? null : PhysicalWebDAVFileInfo.Wrap(provider, contents);
        if (path.Length == 0 && !_mounts.ContainsKey(string.Empty))
        {
            return new VirtualDirectoryContents(_mounts.Keys.Select(name => (IFileInfo)new VirtualDirectoryInfo(name)).ToArray());
        }

        if (path.Length == 0 || _mounts.ContainsKey(path))
        {
            return backing is { Exists: true } ? backing : new VirtualDirectoryContents(Array.Empty<IFileInfo>());
        }

        return backing ?? NotFoundDirectoryContents.Singleton;
    }

    /// <inheritdoc />
    public IChangeToken Watch(string filter)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(filter);
        // Watching every mount is conservative: changes outside the filter can also invalidate it.
        var tokens = _mounts.Keys.Select(path => GetProvider(path).Watch("**/*")).ToArray();
        return tokens.Length == 0 ? NullChangeToken.Singleton : new CompositeChangeToken(tokens);
    }

    /// <summary>Disposes mount providers created by this instance.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var provider in _providers.Values)
            {
                if (provider is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
    }

    private IFileProvider GetProvider(string mountPath)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_providers.TryGetValue(mountPath, out var provider))
            {
                return provider;
            }

            provider = _mounts[mountPath](_serviceProvider);
            _providers.Add(mountPath, provider);
            return provider;
        }
    }

    private (IFileProvider? Provider, string RelativePath) FindMount(string path)
    {
        if (_mounts.ContainsKey(string.Empty))
        {
            return (GetProvider(string.Empty), path);
        }

        var separator = path.IndexOf('/');
        var mount = separator < 0 ? path : path[..separator];
        if (!_mounts.ContainsKey(mount))
        {
            return (null, string.Empty);
        }

        return (GetProvider(mount), separator < 0 ? string.Empty : path[(separator + 1)..]);
    }

    private sealed class VirtualDirectoryInfo(string path) : IFileInfo
    {
        public bool Exists => true;
        public long Length => -1;
        public string? PhysicalPath => null;
        public string Name => path.Length == 0 ? string.Empty : path[(path.LastIndexOf('/') + 1)..];
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => true;
        public Stream CreateReadStream() => throw new InvalidOperationException("A directory cannot be read as a file.");
    }

    private sealed class VirtualDirectoryContents(IReadOnlyCollection<IFileInfo> entries) : IDirectoryContents
    {
        public bool Exists => true;
        public IEnumerator<IFileInfo> GetEnumerator() => entries.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
