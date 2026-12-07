using System.Net;

using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVTransferTests
{
    [Fact]
    public async Task CopiesMovesAndDeletesWithOverwrite()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-transfer-" + Guid.NewGuid());
        var writable = Path.Combine(root, "write");
        var nested = Path.Combine(root, "nested");
        Directory.CreateDirectory(Path.Combine(writable, "source", "child"));
        Directory.CreateDirectory(Path.Combine(writable, "target"));
        Directory.CreateDirectory(Path.Combine(writable, "file-target"));
        Directory.CreateDirectory(Path.Combine(writable, "move-source"));
        Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(writable, "source", "same.txt"), "source");
        File.WriteAllText(Path.Combine(writable, "source", "child", "nested.txt"), "nested");
        File.WriteAllText(Path.Combine(writable, "target", "same.txt"), "old");
        File.WriteAllText(Path.Combine(writable, "target", "keep.txt"), "keep");
        File.WriteAllText(Path.Combine(writable, "single.txt"), "single");
        File.WriteAllText(Path.Combine(writable, "file-target", "old.txt"), "old");
        File.WriteAllText(Path.Combine(writable, "copy-over-file"), "old");
        File.WriteAllText(Path.Combine(writable, "move-source", "inside.txt"), "inside");
        File.WriteAllText(Path.Combine(writable, "move-target"), "old");
        File.WriteAllText(Path.Combine(nested, "protected.txt"), "protected");
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files =>
            {
                files.MountWritablePhysicalDirectory("/write", writable)
                    .Mount("/groups", () => new FileProviderBuilder().MountWritablePhysicalDirectory("/mount", nested).Build())
                    .MountPhysicalDirectory("/readonly", writable);
            });
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "COPY", "/dav/write/source", "/dav/write/target"));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "target", "same.txt")));
            Assert.False(File.Exists(Path.Combine(writable, "target", "keep.txt")));
            Assert.Equal("nested", File.ReadAllText(Path.Combine(writable, "target", "child", "nested.txt")));
            Assert.True(File.Exists(Path.Combine(writable, "source", "same.txt")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "COPY", "/dav/write/source", "/dav/write/copy-over-file"));
            Assert.True(Directory.Exists(Path.Combine(writable, "copy-over-file")));
            Assert.Equal("nested", File.ReadAllText(Path.Combine(writable, "copy-over-file", "child", "nested.txt")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "COPY", "/dav/write/single.txt", "/dav/write/file-target"));
            Assert.True(File.Exists(Path.Combine(writable, "file-target")));
            Assert.Equal("single", File.ReadAllText(Path.Combine(writable, "file-target")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "MOVE", "/dav/write/move-source", "/dav/write/move-target"));
            Assert.False(Directory.Exists(Path.Combine(writable, "move-source")));
            Assert.Equal("inside", File.ReadAllText(Path.Combine(writable, "move-target", "inside.txt")));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "COPY", "/dav/write/source", "/dav/write/target", overwrite: "F"));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "MOVE", "/dav/write/source", "/dav/write/target", overwrite: "F"));
            Assert.Equal("nested", File.ReadAllText(Path.Combine(writable, "source", "child", "nested.txt")));
            File.WriteAllText(Path.Combine(writable, "target", "same.txt"), "old again");
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "COPY", "/dav/write/source", "/dav/write/target", overwrite: "T"));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "target", "same.txt")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "COPY", "/dav/write/source", "/dav/write/empty", depth: "0"));
            Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(writable, "empty")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "MOVE", "/dav/write/source", "/dav/write/moved", depth: "infinity"));
            Assert.False(Directory.Exists(Path.Combine(writable, "source")));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "moved", "same.txt")));
            Assert.Equal("nested", File.ReadAllText(Path.Combine(writable, "moved", "child", "nested.txt")));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "DELETE", "/dav/write/moved", depth: "0"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "DELETE", "/dav/write/moved", depth: "1"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "DELETE", "/dav/write/moved", depth: "2"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "DELETE", "/dav/write/moved", depth: ""));
            Assert.True(Directory.Exists(Path.Combine(writable, "moved")));
            using (var bodyRequest = new HttpRequestMessage(HttpMethod.Delete, "/dav/write/moved"))
            {
                bodyRequest.Content = new StringContent("unexpected");
                bodyRequest.Headers.TransferEncodingChunked = true;
                using var response = await client.SendAsync(bodyRequest, TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
            }
            Assert.True(Directory.Exists(Path.Combine(writable, "moved")));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "DELETE", "/dav/write/moved", depth: "INFINITY"));
            Assert.False(Directory.Exists(Path.Combine(writable, "moved")));
            Assert.Equal(HttpStatusCode.NotFound, await Send(client, "DELETE", "/dav/write/moved"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "DELETE", "/dav"));
            Assert.True(File.Exists(Path.Combine(writable, "target", "same.txt")));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "MOVE", "/dav/groups/mount", "/dav/write/protected-copy"));
            Assert.Equal("protected", File.ReadAllText(Path.Combine(writable, "protected-copy", "protected.txt")));
            Assert.False(File.Exists(Path.Combine(nested, "protected.txt")));
            File.WriteAllText(Path.Combine(nested, "protected.txt"), "restored");
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "DELETE", "/dav/groups/mount"));
            Assert.False(File.Exists(Path.Combine(nested, "protected.txt")));
            Assert.True(Directory.Exists(nested));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "DELETE", "/dav/readonly/target/same.txt"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "COPY", "/dav/write/target", "/dav/write/target/sub"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "MOVE", "/dav/write/target", "/dav/write/x", depth: "0"));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "COPY", "/dav/write/target", "/dav/write/missing/new"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "COPY", "/dav/write/target", "http://other.example/dav/write/new"));
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "COPY", "/dav/write/target/same.txt", "/dav/write/empty"));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "empty")));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "COPY", "/dav/readonly/target/same.txt", "/dav/write/target/same.txt"));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "target", "same.txt")));
            File.Delete(Path.Combine(writable, "empty"));
            Directory.CreateDirectory(Path.Combine(writable, "empty"));
            File.WriteAllText(Path.Combine(writable, "empty", "obsolete.txt"), "obsolete");
            Assert.Equal(HttpStatusCode.NoContent, await Send(client, "MOVE", "/dav/write/target", "/dav/write/empty"));
            Assert.False(Directory.Exists(Path.Combine(writable, "target")));
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "empty", "same.txt")));
            Assert.False(File.Exists(Path.Combine(writable, "empty", "obsolete.txt")));
            using (var request = new HttpRequestMessage(HttpMethod.Delete, "/dav/write/empty/same.txt"))
            {
                request.Headers.TryAddWithoutValidation("If-Match", "*");
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
            }
            Assert.Equal("source", File.ReadAllText(Path.Combine(writable, "empty", "same.txt")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task DestinationBindingRespectsPathBaseAndRejectsOtherMounts()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-transfer-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "file name.txt"), "contents");
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.MountWritablePhysicalDirectory("/write", root));
            await using var app = builder.Build();
            app.UsePathBase("/base");
            app.MapWebDav("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            Assert.Equal(HttpStatusCode.Created, await Send(client, "COPY", "/base/dav/write/file%20name.txt", "/base/dav/write/copy%20name.txt"));
            Assert.Equal("contents", File.ReadAllText(Path.Combine(root, "copy name.txt")));
            var absoluteDestination = new Uri(client.BaseAddress, "/base/dav/write/absolute%20copy.txt").AbsoluteUri;
            Assert.Equal(HttpStatusCode.Created, await Send(client, "COPY", "/base/dav/write/file%20name.txt", absoluteDestination));
            Assert.Equal("contents", File.ReadAllText(Path.Combine(root, "absolute copy.txt")));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "COPY", "/base/dav/write/file%20name.txt", "/base/other/write/copy.txt"));
            Assert.False(File.Exists(Path.Combine(root, "copy.txt")));
            using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/base/dav/write/file%20name.txt");
            request.Headers.TryAddWithoutValidation("Depth", "0");
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.MultiStatus, response.StatusCode);
            var xml = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal("/base/dav/write/file%20name.txt", xml.Descendants(System.Xml.Linq.XName.Get("href", "DAV:")).First().Value);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static async Task<HttpStatusCode> Send(HttpClient client, string method, string path, string? destination = null, string? overwrite = null, string? depth = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (destination is not null)
        {
            request.Headers.TryAddWithoutValidation("Destination", new Uri(client.BaseAddress!, destination).AbsoluteUri);
        }

        if (overwrite is not null)
        {
            request.Headers.TryAddWithoutValidation("Overwrite", overwrite);
        }

        if (depth is not null)
        {
            request.Headers.TryAddWithoutValidation("Depth", depth);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
