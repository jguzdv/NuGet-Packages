using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVReadHandlerTests
{
    [Fact]
    public async Task ReadMethodsUseMountedProvidersAndReturnWebDAVProperties()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-read-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "file name.txt"), "hello world", TestContext.Current.CancellationToken);
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddFileProviders().MountPhysicalDirectory("/mounted", root).Mount("/empty", () => new FileProviderBuilder().Build());
            builder.Services.AddWebDAVServer();
            await using var app = builder.Build();
            app.MapClass1Endpoints("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            var token = TestContext.Current.CancellationToken;

            using var get = await client.GetAsync("/dav/mounted/file%20name.txt", token);
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            Assert.Equal("hello world", await get.Content.ReadAsStringAsync(token));
            Assert.Equal("text/plain", get.Content.Headers.ContentType?.MediaType);
            Assert.Equal(11, get.Content.Headers.ContentLength);

            using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/dav/mounted/file%20name.txt"), token);
            Assert.Equal(HttpStatusCode.OK, head.StatusCode);
            Assert.Equal(get.Content.Headers.ContentLength, head.Content.Headers.ContentLength);
            Assert.Empty(await head.Content.ReadAsByteArrayAsync(token));

            using var rangeRequest = new HttpRequestMessage(HttpMethod.Get, "/dav/mounted/file%20name.txt");
            rangeRequest.Headers.Range = new RangeHeaderValue(0, 4);
            using var range = await client.SendAsync(rangeRequest, token);
            Assert.Equal(HttpStatusCode.PartialContent, range.StatusCode);
            Assert.Equal("hello", await range.Content.ReadAsStringAsync(token));
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/dav/missing", token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/dav/mounted", token)).StatusCode);

            using var list = await PropFindAsync(client, "/dav/mounted", "1", null, token);
            Assert.Equal((HttpStatusCode)207, list.StatusCode);
            var xml = XDocument.Parse(await list.Content.ReadAsStringAsync(token));
            XNamespace dav = "DAV:";
            var responses = xml.Root!.Elements(dav + "response").ToArray();
            Assert.Equal(2, responses.Length);
            Assert.Equal("/dav/mounted/", responses[0].Element(dav + "href")!.Value);
            Assert.Equal("/dav/mounted/file%20name.txt", responses[1].Element(dav + "href")!.Value);
            Assert.NotNull(responses[0].Descendants(dav + "collection").Single());
            Assert.Equal("11", responses[1].Descendants(dav + "getcontentlength").Single().Value);

            const string requestBody = "<propfind xmlns=\"DAV:\" xmlns:x=\"urn:test\"><prop><displayname/><x:unknown/></prop></propfind>";
            using var specific = await PropFindAsync(client, "/dav/mounted/file%20name.txt", "0", requestBody, token);
            var specificXml = XDocument.Parse(await specific.Content.ReadAsStringAsync(token));
            var stats = specificXml.Descendants(dav + "propstat").ToArray();
            Assert.Equal(2, stats.Length);
            Assert.Equal("file name.txt", stats[0].Descendants(dav + "displayname").Single().Value);
            Assert.Equal("HTTP/1.1 404 Not Found", stats[1].Element(dav + "status")!.Value);
            Assert.NotNull(stats[1].Descendants(XName.Get("unknown", "urn:test")).Single());

            using var names = await PropFindAsync(client, "/dav/mounted/file%20name.txt", "0", "<propfind xmlns=\"DAV:\"><propname/></propfind>", token);
            var namesXml = XDocument.Parse(await names.Content.ReadAsStringAsync(token));
            Assert.Equal(string.Empty, namesXml.Descendants(dav + "getcontentlength").Single().Value);
            using var rootList = await PropFindAsync(client, "/dav", "1", null, token);
            var rootXml = XDocument.Parse(await rootList.Content.ReadAsStringAsync(token));
            Assert.Contains(rootXml.Descendants(dav + "href"), element => element.Value == "/dav/empty/");
            using var missing = await PropFindAsync(client, "/dav/missing", "0", null, token);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            foreach (var depth in new string?[] { null, "infinity" })
            {
                using var infinite = await PropFindAsync(client, "/dav", depth, null, token);
                Assert.Equal(HttpStatusCode.Forbidden, infinite.StatusCode);
                Assert.Equal("application/xml", infinite.Content.Headers.ContentType!.MediaType);
                Assert.Equal("utf-8", infinite.Content.Headers.ContentType.CharSet);
                var error = XDocument.Parse(await infinite.Content.ReadAsStringAsync(token));
                Assert.Equal(dav + "error", error.Root!.Name);
                var condition = Assert.Single(error.Root.Elements());
                Assert.Equal(dav + "propfind-finite-depth", condition.Name);
                Assert.Empty(condition.Elements());
            }
            using var invalid = await PropFindAsync(client, "/dav", "2", null, token);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var invalidBody = await PropFindAsync(client, "/dav", "0", "<propfind xmlns=\"DAV:\"><allprop/><propname/></propfind>", token);
            Assert.Equal(HttpStatusCode.BadRequest, invalidBody.StatusCode);
            using var included = await PropFindAsync(client, "/dav/mounted/file%20name.txt", "0", "<propfind xmlns=\"DAV:\" xmlns:x=\"urn:test\"><allprop/><include><x:unknown/></include></propfind>", token);
            var includedXml = XDocument.Parse(await included.Content.ReadAsStringAsync(token));
            Assert.Equal("HTTP/1.1 404 Not Found", includedXml.Descendants(dav + "propstat").Last().Element(dav + "status")!.Value);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task GetReadsNonPhysicalProviderStream()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddFileProviders().Mount("/virtual", () => new MemoryProvider());
        builder.Services.AddWebDAVServer();
        await using var app = builder.Build();
        app.MapClass1Endpoints("/dav");
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var response = await client.GetAsync("/dav/virtual/data.bin", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("in memory", await response.Content.ReadAsStringAsync(token));
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
    }

    private sealed class MemoryProvider : IFileProvider
    {
        public IFileInfo GetFileInfo(string subpath) => subpath == "data.bin" ? new MemoryFile() : new NotFoundFileInfo(subpath);
        public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;
        public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
    }

    private sealed class MemoryFile : IFileInfo
    {
        public bool Exists => true;
        public long Length => 9;
        public string? PhysicalPath => null;
        public string Name => "data.bin";
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => false;
        public Stream CreateReadStream() => new MemoryStream(Encoding.UTF8.GetBytes("in memory"));
    }

    private static async Task<HttpResponseMessage> PropFindAsync(HttpClient client, string path, string? depth, string? body, CancellationToken token)
    {
        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), path);
        if (depth is not null)
        {
            request.Headers.Add("Depth", depth);
        }

        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
        }

        return await client.SendAsync(request, token);
    }
}
