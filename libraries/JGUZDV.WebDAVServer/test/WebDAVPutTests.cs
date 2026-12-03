using System.Net;
using System.Text;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVPutTests
{
    [Fact]
    public async Task PutCreatesAndReplacesFilesAndEnforcesPreconditions()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-put-" + Guid.NewGuid());
        var writable = Path.Combine(root, "writable");
        var nested = Path.Combine(root, "nested");
        Directory.CreateDirectory(writable);
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(writable, "existing.txt"), "original");
        File.SetLastWriteTimeUtc(Path.Combine(writable, "existing.txt"), new DateTime(2024, 1, 2, 3, 4, 5, 987, DateTimeKind.Utc));
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files =>
            {
                files.MountWritablePhysicalDirectory("/write", writable)
                    .Mount("/groups", () => new FileProviderBuilder().MountWritablePhysicalDirectory("/nested", nested).Build())
                    .MountPhysicalDirectory("/readonly", writable);
            });
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/new%20file.txt", "created"));
            Assert.Equal("created", File.ReadAllText(Path.Combine(writable, "new file.txt")));
            using (var response = await client.GetAsync("/dav/write/new%20file.txt", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("created", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            }
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "/dav/write/new%20file.txt", "new"));
            Assert.Equal("new", File.ReadAllText(Path.Combine(writable, "new file.txt")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/groups/nested/chunked.txt", "chunked", chunked: true));
            Assert.Equal("chunked", File.ReadAllText(Path.Combine(nested, "chunked.txt")));
            Assert.False(File.Exists(Path.Combine(writable, "nested", "chunked.txt")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/empty", ""));
            Assert.Empty(File.ReadAllBytes(Path.Combine(writable, "empty")));

            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav", "x"));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav/write", "x"));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "/dav/write/missing/child", "x"));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "/dav/write/existing.txt/child", "x"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "/dav/readonly/new", "x"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "/dav/groups/new", "x"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "/dav/write/range", "x", "Content-Range", "bytes 0-0/1"));
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Send(client, "/dav/write/encoded", "x", "Content-Encoding", "gzip"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "/dav/write/invalid", "x", "If-Match", "invalid"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "/dav/write/invalid-list", "x", "If-None-Match", "*, \"tag\""));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "/dav/write/absent", "x", "If-Match", "*"));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "/dav/write/absent", "x", "If-Match", "\"tag\""));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/none-tag", "x", "If-None-Match", "\"tag\""));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/none", "x", "If-None-Match", "*"));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "/dav/write/existing.txt", "changed", "If-None-Match", "*"));
            Assert.Equal(HttpStatusCode.NotImplemented, await Send(client, "/dav/write/existing.txt", "changed", "If-Match", "\"tag\""));
            Assert.Equal(HttpStatusCode.NotImplemented, await Send(client, "/dav/write/existing.txt", "changed", "If-None-Match", "\"tag\""));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "/dav/write/existing.txt", "changed", "If-Unmodified-Since", "Wed, 21 Oct 2015 07:28:00 GMT"));
            Assert.Equal(HttpStatusCode.NotImplemented, await Send(client, "/dav/write/existing.txt", "changed", "If", "(<opaquelocktoken:example>)"));
            Assert.Equal("original", File.ReadAllText(Path.Combine(writable, "existing.txt")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "/dav/write/existing.txt", "date accepted", "If-Unmodified-Since", "Tue, 02 Jan 2024 03:04:05 GMT"));
            Assert.Equal("date accepted", File.ReadAllText(Path.Combine(writable, "existing.txt")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "/dav/write/existing.txt", "invalid date ignored", "If-Unmodified-Since", "invalid"));
            using (var request = new HttpRequestMessage(HttpMethod.Put, "/dav/write/existing.txt"))
            {
                request.Content = new StringContent("match overrides date");
                request.Headers.TryAddWithoutValidation("If-Match", "*");
                request.Headers.TryAddWithoutValidation("If-Unmodified-Since", "Wed, 21 Oct 2015 07:28:00 GMT");
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
            Assert.Equal("match overrides date", File.ReadAllText(Path.Combine(writable, "existing.txt")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "/dav/write/existing.txt", "replaced", "If-Match", "*"));
            Assert.Equal("replaced", File.ReadAllText(Path.Combine(writable, "existing.txt")));
            Assert.False(File.Exists(Path.Combine(writable, "range")));
            Assert.False(File.Exists(Path.Combine(writable, "encoded")));
            Assert.False(File.Exists(Path.Combine(writable, "absent")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task CancellationAndReadErrorsDoNotReturnSuccess()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-put-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var mounted = new FileProviderBuilder().MountWritablePhysicalDirectory("/write", root).Build();
            var handler = new PutHandler(new WebDAVFileProvider(mounted));
            var context = new DefaultHttpContext();
            var headers = new PutHeaders(context.Request);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.HandleAsync(WebDAVPath.Parse("write/cancelled"), context.Request.Body, headers, cancellation.Token));
            Assert.False(File.Exists(Path.Combine(root, "cancelled")));

            context.Request.Body = new FailingReadStream();
            await Assert.ThrowsAsync<IOException>(() => handler.HandleAsync(WebDAVPath.Parse("write/failed"), context.Request.Body, headers, CancellationToken.None));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private sealed class FailingReadStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Read failed.");
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromException<int>(new IOException("Read failed."));
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static async Task<HttpStatusCode> Send(HttpClient client, string path, string body, string? name = null, string? value = null, bool chunked = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path);
        request.Content = new StringContent(body, Encoding.UTF8, "application/octet-stream");
        request.Headers.TransferEncodingChunked = chunked;
        if (name is "Content-Range" or "Content-Encoding")
        {
            request.Content.Headers.TryAddWithoutValidation(name, value);
        }
        else if (name is not null)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
