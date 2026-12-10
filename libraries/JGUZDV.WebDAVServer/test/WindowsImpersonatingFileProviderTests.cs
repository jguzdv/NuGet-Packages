using System.Collections;
using System.Runtime.Versioning;
using System.Security.Principal;

using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

[SupportedOSPlatform("windows")]
public class WindowsImpersonatingFileProviderTests
{
    [Fact]
    public async Task DeferredOperationsAndAsyncStreamsRunImpersonated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var identity = WindowsIdentity.GetCurrent();
        using var before = WindowsIdentity.GetCurrent(true);
        var backing = new CheckedProvider();
        using var provider = new WindowsImpersonatingFileProvider(identity.AccessToken, () =>
        {
            AssertImpersonating();
            return backing;
        }, NullLogger<WindowsImpersonatingFileProvider>.Instance);

        var info = provider.GetFileInfo("file");
        Assert.True(info.Exists);
        Assert.Equal("file", info.Name);
        var properties = Assert.IsAssignableFrom<IWebDAVProperties>(info);
        Assert.Equal(DateTimeOffset.UnixEpoch, properties.CreationDate);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), properties.LastAccessTime);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(2), properties.LastWriteTime);
        Assert.Equal(FileAttributes.Normal, properties.Attributes);
        var contents = provider.GetDirectoryContents("");
        Assert.True(contents.Exists);
        var child = Assert.Single(contents);
        Assert.Equal("file", child.Name);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), Assert.IsAssignableFrom<IWebDAVProperties>(child).LastAccessTime);
        Assert.False(provider.Watch("*").HasChanged);

        await using (var read = info.CreateReadStream())
        {
            var bytes = new byte[3];
            Assert.Equal(3, await read.ReadAsync(bytes.AsMemory(), TestContext.Current.CancellationToken));
            Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        }
        await using (var write = provider.CreateWriteStream("file", FileMode.Create))
        {
            await write.WriteAsync(new byte[] { 4, 5 }.AsMemory(), TestContext.Current.CancellationToken);
            await write.FlushAsync(TestContext.Current.CancellationToken);
        }
        Assert.Equal(FileMode.Create, backing.Mode);
        Assert.Equal(new byte[] { 4, 5 }, backing.Written);
        Assert.Equal(DirectoryCreationResult.Created, provider.CreateDirectory("directory"));
        Assert.Equal("directory", backing.CreatedDirectory);
        provider.Delete("file");
        Assert.Equal("file", backing.DeletedPath);
        Assert.Throws<InvalidOperationException>(() => provider.GetFileInfo("error"));
        using var after = WindowsIdentity.GetCurrent(true);
        Assert.Equal(before?.User, after?.User);
        provider.Dispose();
        Assert.True(backing.Disposed);
        Assert.Throws<ObjectDisposedException>(() => provider.GetFileInfo("file"));
        Assert.Throws<ObjectDisposedException>(() => _ = info.Exists);
    }

    [Fact]
    public void PhysicalMountReadsAndWritesUnderToken()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            using var wrapped = new WindowsImpersonatingFileProvider(identity.AccessToken, () => new WritablePhysicalFileProvider(root), NullLogger<WindowsImpersonatingFileProvider>.Instance);
            Assert.Null(wrapped.GetFileInfo("").PhysicalPath);
            var missing = wrapped.GetFileInfo("missing.txt");
            Assert.False(missing.Exists);
            Assert.Equal(Path.Combine(root, "missing.txt"), missing.PhysicalPath);
            Assert.Null(wrapped.GetFileInfo("../escape.txt").PhysicalPath);
            using var files = new FileProviderBuilder()
                .Mount("home", () => new WindowsImpersonatingFileProvider(identity.AccessToken, () => new WritablePhysicalFileProvider(root), NullLogger<WindowsImpersonatingFileProvider>.Instance))
                .Build();
            using (var writer = new StreamWriter(files.CreateWriteStream("home/test.txt")))
            {
                writer.Write("hello");
            }

            var entry = Assert.Single(files.GetDirectoryContents("home"));
            using var reader = new StreamReader(entry.CreateReadStream());
            Assert.Equal("hello", reader.ReadToEnd());
            Assert.Equal(DirectoryCreationResult.Created, files.CreateDirectory("home/directory"));
            Assert.True(Directory.Exists(Path.Combine(root, "directory")));
            Assert.True(files.GetFileInfo("home/directory").IsDirectory);
            var properties = Assert.IsAssignableFrom<IWebDAVProperties>(files.GetFileInfo("home/test.txt"));
            Assert.Equal(File.GetAttributes(Path.Combine(root, "test.txt")), properties.Attributes);
            var cachedWriteTime = properties.LastWriteTime;
            File.SetLastWriteTimeUtc(Path.Combine(root, "test.txt"), new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            Assert.Equal(cachedWriteTime, properties.LastWriteTime);
            Assert.Equal(new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.Zero), Assert.IsAssignableFrom<IWebDAVProperties>(files.GetFileInfo("home/test.txt")).LastWriteTime);
            Assert.Equal(File.GetAttributes(Path.Combine(root, "directory")), Assert.IsAssignableFrom<IWebDAVProperties>(files.GetFileInfo("home/directory")).Attributes);
            Assert.Equal(File.GetAttributes(Path.Combine(root, "test.txt")), Assert.IsAssignableFrom<IWebDAVProperties>(entry).Attributes);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ReturnedResourcesCanBeDisposedAfterProvider()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var identity = WindowsIdentity.GetCurrent();
        var backing = new CheckedProvider();
        var provider = new WindowsImpersonatingFileProvider(identity.AccessToken, () => backing, NullLogger<WindowsImpersonatingFileProvider>.Instance);
        var stream = provider.CreateWriteStream("file");
        var enumerator = provider.GetDirectoryContents("").GetEnumerator();
        provider.Dispose();
        Assert.Throws<ObjectDisposedException>(() => stream.WriteByte(1));
        Assert.Throws<ObjectDisposedException>(() => enumerator.MoveNext());
        enumerator.Dispose();
        await stream.DisposeAsync();
        Assert.Empty(backing.Written!);
    }

    [Fact]
    public void ReadOnlyProvidersRejectWritesAndFactoryFailuresPropagate()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var identity = WindowsIdentity.GetCurrent();
        Assert.Throws<InvalidOperationException>(() => new WindowsImpersonatingFileProvider(identity.AccessToken, () => throw new InvalidOperationException("factory failed"), NullLogger<WindowsImpersonatingFileProvider>.Instance));
        Assert.Throws<InvalidOperationException>(() => new WindowsImpersonatingFileProvider(identity.AccessToken, () => null!, NullLogger<WindowsImpersonatingFileProvider>.Instance));
        using var provider = new WindowsImpersonatingFileProvider(identity.AccessToken, () => new NullFileProvider(), NullLogger<WindowsImpersonatingFileProvider>.Instance);
        Assert.Null(provider.GetFileInfo("file").PhysicalPath);
        Assert.Throws<NotSupportedException>(() => provider.CreateWriteStream("file"));
        Assert.Equal(DirectoryCreationResult.Forbidden, provider.CreateDirectory("directory"));
    }

    [SupportedOSPlatform("windows")]
    private static void AssertImpersonating()
    {
        using var current = WindowsIdentity.GetCurrent(true);
        Assert.NotNull(current);
    }

    [SupportedOSPlatform("windows")]
    private sealed class CheckedProvider : IFileProvider, IWritableFileProvider, IDisposable
    {
        public FileMode Mode { get; private set; }
        public byte[]? Written { get; private set; }
        public string? CreatedDirectory { get; private set; }
        public string? DeletedPath { get; private set; }
        public bool Disposed { get; private set; }
        public IFileInfo GetFileInfo(string subpath)
        {
            AssertImpersonating();
            if (subpath == "error")
            {
                throw new InvalidOperationException("error");
            }

            return new CheckedFileInfo();
        }
        public IDirectoryContents GetDirectoryContents(string subpath)
        {
            AssertImpersonating();
            return new CheckedContents();
        }
        public IChangeToken Watch(string filter)
        {
            AssertImpersonating();
            return NullChangeToken.Singleton;
        }
        public Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew)
        {
            AssertImpersonating();
            Mode = fileMode;
            return new CheckedStream([], bytes => Written = bytes);
        }
        public DirectoryCreationResult CreateDirectory(string subpath)
        {
            AssertImpersonating();
            CreatedDirectory = subpath;
            return DirectoryCreationResult.Created;
        }
        public void Delete(string subpath)
        {
            AssertImpersonating();
            DeletedPath = subpath;
        }
        public void Dispose()
        {
            AssertImpersonating();
            Disposed = true;
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class CheckedFileInfo : IFileInfo, IWebDAVProperties
    {
        public DateTimeOffset? CreationDate { get { AssertImpersonating(); return DateTimeOffset.UnixEpoch; } }
        public DateTimeOffset? LastAccessTime { get { AssertImpersonating(); return DateTimeOffset.UnixEpoch.AddDays(1); } }
        public DateTimeOffset? LastWriteTime { get { AssertImpersonating(); return DateTimeOffset.UnixEpoch.AddDays(2); } }
        public FileAttributes? Attributes { get { AssertImpersonating(); return FileAttributes.Normal; } }
        public bool Exists { get { AssertImpersonating(); return true; } }
        public long Length { get { AssertImpersonating(); return 3; } }
        public string? PhysicalPath { get { AssertImpersonating(); return null; } }
        public string Name { get { AssertImpersonating(); return "file"; } }
        public DateTimeOffset LastModified { get { AssertImpersonating(); return DateTimeOffset.UnixEpoch; } }
        public bool IsDirectory { get { AssertImpersonating(); return false; } }
        public Stream CreateReadStream()
        {
            AssertImpersonating();
            return new CheckedStream([1, 2, 3], null);
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class CheckedContents : IDirectoryContents
    {
        public bool Exists { get { AssertImpersonating(); return true; } }
        public IEnumerator<IFileInfo> GetEnumerator()
        {
            AssertImpersonating();
            yield return new CheckedFileInfo();
            AssertImpersonating();
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [SupportedOSPlatform("windows")]
    private sealed class CheckedStream(byte[] data, Action<byte[]>? onDispose) : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            AssertImpersonating();
            await Task.Yield();
            AssertImpersonating();
            data.AsMemory().CopyTo(buffer);
            return data.Length;
        }
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            AssertImpersonating();
            await Task.Yield();
            AssertImpersonating();
            base.Write(buffer.Span);
        }
        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            AssertImpersonating();
            return Task.CompletedTask;
        }
        public override ValueTask DisposeAsync()
        {
            AssertImpersonating();
            onDispose?.Invoke(ToArray());
            return base.DisposeAsync();
        }
    }
}
