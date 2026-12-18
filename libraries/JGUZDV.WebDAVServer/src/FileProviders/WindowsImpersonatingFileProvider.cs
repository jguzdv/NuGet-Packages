using System.Collections;
using System.Runtime.Versioning;
using System.Security.Principal;

using JGUZDV.WebDAVServer.AspNetCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Microsoft.Win32.SafeHandles;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Runs a provider's file operations under a Windows access token.</summary>
/// <remarks>The caller owns the token and must keep it valid until this provider and its returned objects are no longer in use.</remarks>
[SupportedOSPlatform("windows")]
public sealed class WindowsImpersonatingFileProvider : IFileProvider, IWritableFileProvider, IDisposable
{
    private readonly SafeAccessTokenHandle _token;
    private readonly IFileProvider _provider;
    private int _disposed;

    /// <summary>Creates and owns a provider using the supplied token. The caller retains ownership of the token.</summary>
    public WindowsImpersonatingFileProvider(SafeAccessTokenHandle token, Func<IFileProvider> factory, ILogger<WindowsImpersonatingFileProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(factory);
        if (token.IsInvalid || token.IsClosed)
        {
            throw new ArgumentException("The access token must be valid and open.", nameof(token));
        }

        _token = token;
        _provider = WindowsIdentity.RunImpersonated(token, () => factory() ?? throw new InvalidOperationException("The provider factory returned null."));
        LogMessages.ImpersonatingProviderCreated(logger);
    }

    /// <inheritdoc />
    public IFileInfo GetFileInfo(string subpath) => Run(() => new FileInfo(this, PhysicalWebDAVFileInfo.Wrap(_provider, _provider.GetFileInfo(subpath))));

    /// <inheritdoc />
    public IDirectoryContents GetDirectoryContents(string subpath) => Run(() => new DirectoryContents(this, PhysicalWebDAVFileInfo.Wrap(_provider, _provider.GetDirectoryContents(subpath))));

    /// <inheritdoc />
    public IChangeToken Watch(string filter) => Run(() => _provider.Watch(filter));

    /// <inheritdoc />
    public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew) => Run(() =>
    {
        if (_provider is not IWritableFileProvider writable)
        {
            throw new NotSupportedException("The wrapped provider does not support writes.");
        }

        return Run(() => writable.CreateWriteStream(subpath, fileMode));
    });

    /// <inheritdoc />
    public DirectoryCreationResult CreateDirectory(string subpath) => Run(() =>
        _provider is IWritableFileProvider writable
            ? writable.CreateDirectory(subpath)
            : DirectoryCreationResult.Forbidden);

    /// <inheritdoc />
    public void Delete(string subpath) => Run(() =>
    {
        if (_provider is not IWritableFileProvider writable)
        {
            throw new NotSupportedException("The wrapped provider does not support deletion.");
        }

        writable.Delete(subpath);
    });

    /// <summary>Disposes the wrapped provider under impersonation. The access token is not disposed.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0 && _provider is IDisposable disposable)
        {
            WindowsIdentity.RunImpersonated(_token, disposable.Dispose);
        }
    }

    private T Run<T>(Func<T> action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return WindowsIdentity.RunImpersonated(_token, action);
    }

    private void Run(Action action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        WindowsIdentity.RunImpersonated(_token, action);
    }

    private sealed class FileInfo : IFileInfo, IWebDAVProperties
    {
        private readonly IFileInfo _inner;
        private readonly WindowsImpersonatingFileProvider _owner;

        public FileInfo(WindowsImpersonatingFileProvider owner, IFileInfo inner)
        {
            _inner = inner;
            _owner = owner;

            if (inner is IWebDAVProperties webDAVProperties)
            {
                CreationDate = webDAVProperties.CreationDate;
                LastAccessTime = webDAVProperties.LastAccessTime;
                LastWriteTime = webDAVProperties.LastWriteTime;
                Attributes = webDAVProperties.Attributes;
            }

            Exists = _inner.Exists;
            Length = _inner.Exists ? _inner.Length : 0;
            PhysicalPath = _inner.PhysicalPath;
            Name = _inner.Name;
            LastModified = _inner.LastModified;
            IsDirectory = _inner.IsDirectory;
        }

        public DateTimeOffset? CreationDate { get; }
        public DateTimeOffset? LastAccessTime { get; }
        public DateTimeOffset? LastWriteTime { get; }
        public FileAttributes? Attributes { get; }
        public bool Exists { get; }
        public long Length { get; }
        public string? PhysicalPath { get; }
        public string Name { get; }
        public DateTimeOffset LastModified { get; }
        public bool IsDirectory { get; }

        public Stream CreateReadStream() => _owner.Run(() => _inner.CreateReadStream());
    }

    private sealed class DirectoryContents : IDirectoryContents
    {
        private readonly IEnumerable<IFileInfo> _contents;

        public DirectoryContents(WindowsImpersonatingFileProvider owner, IDirectoryContents inner)
        {
            Exists = inner.Exists;
            _contents = inner.Select(fileInfo => new FileInfo(owner, fileInfo)).ToList();
        }

        public bool Exists { get; }

        public IEnumerator<IFileInfo> GetEnumerator() => _contents.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
