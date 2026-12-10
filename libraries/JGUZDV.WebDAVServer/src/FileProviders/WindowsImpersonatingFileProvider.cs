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
    public IFileInfo GetFileInfo(string subpath) => Run(() => new ImpersonatingFileInfo(this, PhysicalWebDAVFileInfo.Wrap(_provider, _provider.GetFileInfo(subpath))));

    /// <inheritdoc />
    public IDirectoryContents GetDirectoryContents(string subpath) => Run(() => new ImpersonatingDirectoryContents(this, PhysicalWebDAVFileInfo.Wrap(_provider, _provider.GetDirectoryContents(subpath))));

    /// <inheritdoc />
    public IChangeToken Watch(string filter) => Run(() => _provider.Watch(filter));

    /// <inheritdoc />
    public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew) => Run(() =>
    {
        if (_provider is not IWritableFileProvider writable)
        {
            throw new NotSupportedException("The wrapped provider does not support writes.");
        }

        return new ImpersonatingStream(this, writable.CreateWriteStream(subpath, fileMode));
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

    private Task RunAsync(Func<Task> action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return WindowsIdentity.RunImpersonatedAsync(_token, action);
    }

    private Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return WindowsIdentity.RunImpersonatedAsync(_token, action);
    }

    private sealed class ImpersonatingFileInfo(WindowsImpersonatingFileProvider owner, IFileInfo inner) : IFileInfo, IWebDAVProperties
    {
        public DateTimeOffset? CreationDate => owner.Run(() => (inner as IWebDAVProperties)?.CreationDate);
        public DateTimeOffset? LastAccessTime => owner.Run(() => (inner as IWebDAVProperties)?.LastAccessTime);
        public DateTimeOffset? LastWriteTime => owner.Run(() => (inner as IWebDAVProperties)?.LastWriteTime);
        public FileAttributes? Attributes => owner.Run(() => (inner as IWebDAVProperties)?.Attributes);
        public bool Exists => owner.Run(() => inner.Exists);
        public long Length => owner.Run(() => inner.Length);
        public string? PhysicalPath => owner.Run(() => inner.PhysicalPath);
        public string Name => owner.Run(() => inner.Name);
        public DateTimeOffset LastModified => owner.Run(() => inner.LastModified);
        public bool IsDirectory => owner.Run(() => inner.IsDirectory);
        public Stream CreateReadStream() => owner.Run(() => new ImpersonatingStream(owner, inner.CreateReadStream()));
    }

    private sealed class ImpersonatingDirectoryContents(WindowsImpersonatingFileProvider owner, IDirectoryContents inner) : IDirectoryContents
    {
        public bool Exists => owner.Run(() => inner.Exists);
        public IEnumerator<IFileInfo> GetEnumerator() => owner.Run(() => new ImpersonatingEnumerator(owner, inner.GetEnumerator()));
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class ImpersonatingEnumerator(WindowsImpersonatingFileProvider owner, IEnumerator<IFileInfo> inner) : IEnumerator<IFileInfo>
    {
        public IFileInfo Current => owner.Run(() => new ImpersonatingFileInfo(owner, inner.Current));
        object IEnumerator.Current => Current;
        public bool MoveNext() => owner.Run(inner.MoveNext);
        public void Reset() => owner.Run(inner.Reset);
        public void Dispose() => WindowsIdentity.RunImpersonated(owner._token, inner.Dispose);
    }

    private sealed class ImpersonatingStream(WindowsImpersonatingFileProvider owner, Stream inner) : Stream
    {
        public override bool CanRead => owner.Run(() => inner.CanRead);
        public override bool CanSeek => owner.Run(() => inner.CanSeek);
        public override bool CanWrite => owner.Run(() => inner.CanWrite);
        public override bool CanTimeout => owner.Run(() => inner.CanTimeout);
        public override long Length => owner.Run(() => inner.Length);
        public override long Position { get => owner.Run(() => inner.Position); set => owner.Run(() => inner.Position = value); }
        public override int ReadTimeout { get => owner.Run(() => inner.ReadTimeout); set => owner.Run(() => inner.ReadTimeout = value); }
        public override int WriteTimeout { get => owner.Run(() => inner.WriteTimeout); set => owner.Run(() => inner.WriteTimeout = value); }
        public override void Flush() => owner.Run(inner.Flush);
        public override Task FlushAsync(CancellationToken cancellationToken) => owner.RunAsync(() => inner.FlushAsync(cancellationToken));
        public override int Read(byte[] buffer, int offset, int count) => owner.Run(() => inner.Read(buffer, offset, count));
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => owner.RunAsync(() => inner.ReadAsync(buffer, offset, count, cancellationToken));
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => new(owner.RunAsync(() => inner.ReadAsync(buffer, cancellationToken).AsTask()));
        public override long Seek(long offset, SeekOrigin origin) => owner.Run(() => inner.Seek(offset, origin));
        public override void SetLength(long value) => owner.Run(() => inner.SetLength(value));
        public override void Write(byte[] buffer, int offset, int count) => owner.Run(() => inner.Write(buffer, offset, count));
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => owner.RunAsync(() => inner.WriteAsync(buffer, offset, count, cancellationToken));
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => new(owner.RunAsync(() => inner.WriteAsync(buffer, cancellationToken).AsTask()));
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                WindowsIdentity.RunImpersonated(owner._token, inner.Dispose);
            }

            base.Dispose(disposing);
        }
        public override async ValueTask DisposeAsync()
        {
            await WindowsIdentity.RunImpersonatedAsync(owner._token, () => inner.DisposeAsync().AsTask()).ConfigureAwait(false);
            GC.SuppressFinalize(this);
        }
    }
}
