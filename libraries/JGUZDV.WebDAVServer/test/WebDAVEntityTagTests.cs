using System.Buffers.Binary;
using System.Security.Cryptography;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.FileProviders;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVEntityTagTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 4)]
    [InlineData(4096, 4096)]
    [InlineData(8193, 8193)]
    [InlineData(20000, 10000)]
    public async Task ReadsAtMostConfiguredPrefixAndHashesMetadata(int prefixBytes, int expectedBytes)
    {
        var bytes = Enumerable.Range(0, 10000).Select(index => (byte)(index % 251)).ToArray();
        var file = new CountingFile(bytes);
        using var mounted = new FileProviderBuilder().Mount("files", () => new TestProvider(file)).Build();
        var provider = new WebDAVFileProvider(mounted);
        var generator = new PrefixEntityTagGenerator(Options.Create(new WebDAVServerOptions { EntityTagPrefixBytes = prefixBytes }));
        var info = provider.GetFileInfo("files/file.bin");
        var tag = await generator.GetEntityTagAsync(info, TestContext.Current.CancellationToken);
        Assert.Equal(expectedBytes, file.BytesRead);
        Assert.True(file.StreamDisposed);
        var input = new byte[16 + expectedBytes];
        BinaryPrimitives.WriteInt64LittleEndian(input, bytes.Length);
        BinaryPrimitives.WriteInt64LittleEndian(input.AsSpan(8), file.LastModified.UtcTicks);
        bytes.AsSpan(0, expectedBytes).CopyTo(input.AsSpan(16));
        Assert.Equal("W/\"" + Convert.ToHexString(SHA256.HashData(input)) + "\"", tag);
    }

    [Fact]
    public async Task CancellationDuringReadDisposesOwnedStream()
    {
        using var cancellation = new CancellationTokenSource();
        var file = new CountingFile([1, 2, 3, 4, 5], () => cancellation.Cancel());
        var generator = new PrefixEntityTagGenerator(Options.Create(new WebDAVServerOptions { EntityTagPrefixBytes = 5 }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => generator.GetEntityTagAsync(file, cancellation.Token));
        Assert.Equal(3, file.BytesRead);
        Assert.True(file.StreamDisposed);
    }

    [Fact]
    public void DefaultsToFourKibibytesAndRejectsNegativeLimits()
    {
        var options = new WebDAVServerOptions();
        Assert.Equal(4096, options.EntityTagPrefixBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.EntityTagPrefixBytes = -1);
    }

    private sealed class TestProvider(CountingFile file) : IFileProvider
    {
        public IFileInfo GetFileInfo(string subpath) => subpath == "file.bin" ? file : new NotFoundFileInfo(subpath);
        public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;
        public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
    }

    private sealed class CountingFile(byte[] bytes, Action? onRead = null) : IFileInfo
    {
        public int BytesRead { get; private set; }
        public bool StreamDisposed { get; private set; }
        public bool Exists => true;
        public long Length => bytes.Length;
        public string? PhysicalPath => "test.bin";
        public string Name => "file.bin";
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => false;
        public Stream CreateReadStream() => new CountingStream(bytes, count => { BytesRead += count; onRead?.Invoke(); }, () => StreamDisposed = true);
    }

    private sealed class CountingStream(byte[] bytes, Action<int> onRead, Action onDispose) : MemoryStream(bytes, writable: false)
    {
        public override int Read(Span<byte> buffer) => throw new InvalidOperationException("Synchronous reads are not expected.");

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            var read = base.Read(buffer.Span[..Math.Min(buffer.Length, 3)]);
            onRead(read);
            return read;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                onDispose();
            }

            base.Dispose(disposing);
        }
    }
}
