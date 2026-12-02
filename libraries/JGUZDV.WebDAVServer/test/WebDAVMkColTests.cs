using System.Net;
using System.Text;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVMkColTests
{
    [Fact]
    public async Task CreatesCollectionsAndRejectsInvalidRequests()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-mkcol-" + Guid.NewGuid());
        var other = Path.Combine(root, "nested-mount");
        var writable = Path.Combine(root, "writable");
        Directory.CreateDirectory(other);
        Directory.CreateDirectory(writable);
        File.WriteAllText(Path.Combine(writable, "file"), "contents");
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddFileProviders()
                .MountWritablePhysicalDirectory("/write", writable)
                .Mount("/groups", () => new FileProviderBuilder().MountWritablePhysicalDirectory("/nested", other).Build())
                .MountPhysicalDirectory("/readonly", writable);
            builder.Services.AddWebDAVServer();
            await using var app = builder.Build();
            app.MapClass1Endpoints("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/new%20folder"));
            Assert.True(Directory.Exists(Path.Combine(writable, "new folder")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/new%20folder/child"));
            Assert.True(Directory.Exists(Path.Combine(writable, "new folder", "child")));
            using (var propfind = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/write/new%20folder"))
            {
                propfind.Headers.TryAddWithoutValidation("Depth", "0");
                using var result = await client.SendAsync(propfind, TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.MultiStatus, result.StatusCode);
                var xml = await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                Assert.Contains("collection", xml);
                Assert.Contains("new folder", xml);
            }
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav/write/new%20folder"));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav/write/file"));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav/write"));
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await Send(client, "/dav"));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "/dav/write/missing/child"));
            Assert.False(Directory.Exists(Path.Combine(writable, "missing")));
            Assert.Equal(HttpStatusCode.Conflict, await Send(client, "/dav/write/file/child"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "/dav/readonly/new"));
            Assert.Equal(HttpStatusCode.Forbidden, await Send(client, "/dav/groups/new"));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/groups/nested/new"));
            Assert.True(Directory.Exists(Path.Combine(other, "new")));
            Assert.False(Directory.Exists(Path.Combine(writable, "nested", "new")));

            Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Send(client, "/dav/write/with-body", body: "x"));
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Send(client, "/dav/write/chunked-body", body: "x", chunked: true));
            Assert.False(Directory.Exists(Path.Combine(writable, "with-body")));
            Assert.False(Directory.Exists(Path.Combine(writable, "chunked-body")));
            Assert.Equal(HttpStatusCode.PreconditionFailed, await Send(client, "/dav/write/match", "If-Match", "*"));
            Assert.False(Directory.Exists(Path.Combine(writable, "match")));
            Assert.Equal(HttpStatusCode.Created, await Send(client, "/dav/write/none-match", "If-None-Match", "*"));
            Assert.Equal(HttpStatusCode.BadRequest, await Send(client, "/dav/write/invalid", "If-None-Match", "invalid"));
            Assert.Equal(HttpStatusCode.NotImplemented, await Send(client, "/dav/write/conditional", "If", "(<opaquelocktoken:example>)"));
            Assert.False(Directory.Exists(Path.Combine(writable, "conditional")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static async Task<HttpStatusCode> Send(HttpClient client, string path, string? name = null, string? value = null, string? body = null, bool chunked = false)
    {
        using var request = new HttpRequestMessage(new HttpMethod("MKCOL"), path);
        if (name is not null)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
            request.Headers.TransferEncodingChunked = chunked;
        }
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
