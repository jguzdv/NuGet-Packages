using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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
            Directory.CreateDirectory(Path.Combine(root, "folder"));
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files =>
            {
                files.MountPhysicalDirectory("/mounted", root).Mount("/empty", () => new FileProviderBuilder().Build());
            });
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            await app.StartAsync(TestContext.Current.CancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Microsoft-WebDAV-MiniRedir/10.0");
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
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head })
            {
                using var conditionalRequest = new HttpRequestMessage(method, "/dav/mounted/file%20name.txt");
                conditionalRequest.Headers.TryAddWithoutValidation("If", "(<opaquelocktoken:example>)");
                using var conditionalResponse = await client.SendAsync(conditionalRequest, token);
                Assert.Equal(HttpStatusCode.NotImplemented, conditionalResponse.StatusCode);
            }

            using var list = await PropFindAsync(client, "/dav/mounted", "1", null, token);
            Assert.Equal((HttpStatusCode)207, list.StatusCode);
            var xml = XDocument.Parse(await list.Content.ReadAsStringAsync(token));
            XNamespace dav = "DAV:";
            var responses = xml.Root!.Elements(dav + "response").ToArray();
            Assert.Equal(3, responses.Length);
            Assert.Equal("/dav/mounted/", responses[0].Element(dav + "href")!.Value);
            Assert.NotNull(responses[0].Descendants(dav + "collection").Single());
            var fileResponse = responses.Single(response => response.Element(dav + "href")!.Value == "/dav/mounted/file%20name.txt");
            Assert.Equal("11", fileResponse.Descendants(dav + "getcontentlength").Single().Value);
            Assert.Equal(get.Headers.ETag!.ToString(), fileResponse.Descendants(dav + "getetag").Single().Value);
            XNamespace microsoft = "urn:schemas-microsoft-com:";
            var physicalFile = new FileInfo(Path.Combine(root, "file name.txt"));
            Assert.Equal(physicalFile.CreationTimeUtc.ToString("R", CultureInfo.InvariantCulture), fileResponse.Descendants(microsoft + "Win32CreationTime").Single().Value);
            Assert.Equal(physicalFile.LastAccessTimeUtc.ToString("R", CultureInfo.InvariantCulture), fileResponse.Descendants(microsoft + "Win32LastAccessTime").Single().Value);
            Assert.Equal(physicalFile.LastWriteTimeUtc.ToString("R", CultureInfo.InvariantCulture), fileResponse.Descendants(microsoft + "Win32LastModifiedTime").Single().Value);
            Assert.Equal(((uint)physicalFile.Attributes).ToString("X8", CultureInfo.InvariantCulture), fileResponse.Descendants(microsoft + "Win32FileAttributes").Single().Value);
            var folderResponse = responses.Single(response => response.Element(dav + "href")!.Value == "/dav/mounted/folder/");
            Assert.Equal(((uint)File.GetAttributes(Path.Combine(root, "folder"))).ToString("X8", CultureInfo.InvariantCulture), folderResponse.Descendants(microsoft + "Win32FileAttributes").Single().Value);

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
            Assert.Equal(string.Empty, namesXml.Descendants(microsoft + "Win32CreationTime").Single().Value);
            using var windows = await PropFindAsync(client, "/dav/mounted/file%20name.txt", "0", "<propfind xmlns=\"DAV:\" xmlns:z=\"urn:schemas-microsoft-com:\"><prop><z:Win32LastModifiedTime/><Win32LastModifiedTime/></prop></propfind>", token);
            var windowsXml = XDocument.Parse(await windows.Content.ReadAsStringAsync(token));
            Assert.Equal(physicalFile.LastWriteTimeUtc.ToString("R", CultureInfo.InvariantCulture), windowsXml.Descendants(microsoft + "Win32LastModifiedTime").Single().Value);
            Assert.Equal("HTTP/1.1 404 Not Found", windowsXml.Descendants(dav + "propstat").Last().Element(dav + "status")!.Value);
            Assert.Single(windowsXml.Descendants(dav + "Win32LastModifiedTime"));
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
            foreach (var body in new[] { "<unclosed>", "<d:propfind xmlns:d=\"DAV:\"><d:prop><x:name xmlns:x=\"\"/></d:prop></d:propfind>" })
            {
                using var malformedRequest = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/mounted/");
                malformedRequest.Headers.TryAddWithoutValidation("Depth", "0");
                malformedRequest.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
                malformedRequest.Content.Headers.TryAddWithoutValidation("Content-Type", "application/xml");
                using var malformedResponse = await client.SendAsync(malformedRequest, token);
                Assert.Equal(HttpStatusCode.BadRequest, malformedResponse.StatusCode);
            }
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
        builder.Services.AddWebDAVServer().AddFileProvider(files =>
        {
            files.Mount("/virtual", () => new MemoryProvider())
                .Mount("/nested", () => new FileProviderBuilder().Mount("/metadata", () => new MetadataProvider()).Build());
        });
        await using var app = builder.Build();
        app.MapWebDav("/dav");
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Microsoft-WebDAV-MiniRedir/10.0");
        using var response = await client.GetAsync("/dav/virtual/data.bin", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("in memory", await response.Content.ReadAsStringAsync(token));
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        using var properties = await PropFindAsync(client, "/dav/virtual/data.bin", "0", "<propfind xmlns=\"DAV:\" xmlns:z=\"urn:schemas-microsoft-com:\"><prop><z:Win32CreationTime/><z:Win32FileAttributes/></prop></propfind>", token);
        var xml = XDocument.Parse(await properties.Content.ReadAsStringAsync(token));
        XNamespace dav = "DAV:";
        XNamespace microsoft = "urn:schemas-microsoft-com:";
        Assert.Equal("HTTP/1.1 404 Not Found", xml.Descendants(dav + "propstat").Single().Element(dav + "status")!.Value);
        Assert.Single(xml.Descendants(microsoft + "Win32CreationTime"));
        Assert.Single(xml.Descendants(microsoft + "Win32FileAttributes"));

        using var supplied = await PropFindAsync(client, "/dav/nested/metadata/data.bin", "0", null, token);
        var suppliedXml = XDocument.Parse(await supplied.Content.ReadAsStringAsync(token));
        Assert.Equal("Thu, 01 Jan 1970 00:00:00 GMT", suppliedXml.Descendants(microsoft + "Win32CreationTime").Single().Value);
        Assert.Equal("Fri, 02 Jan 1970 00:00:00 GMT", suppliedXml.Descendants(microsoft + "Win32LastAccessTime").Single().Value);
        Assert.Equal("Sat, 03 Jan 1970 00:00:00 GMT", suppliedXml.Descendants(microsoft + "Win32LastModifiedTime").Single().Value);
        Assert.Equal("00000021", suppliedXml.Descendants(microsoft + "Win32FileAttributes").Single().Value);
        using var listing = await PropFindAsync(client, "/dav/nested/metadata", "1", null, token);
        var listingXml = XDocument.Parse(await listing.Content.ReadAsStringAsync(token));
        Assert.Equal("Fri, 02 Jan 1970 00:00:00 GMT", listingXml.Descendants(microsoft + "Win32LastAccessTime").Single().Value);
    }

    [Theory]
    [InlineData("GET", "Range", "bytes=0-1", 206, "in")]
    [InlineData("GET", "If-None-Match", "\"version\"", 304, "")]
    [InlineData("HEAD", "If-None-Match", "\"version\"", 304, "")]
    [InlineData("GET", "If-Match", "\"other\"", 412, "")]
    [InlineData("HEAD", "If-Match", "\"other\"", 412, "")]
    [InlineData("GET", "If-Modified-Since", "Fri, 02 Jan 1970 00:00:00 GMT", 304, "")]
    [InlineData("GET", "If-Unmodified-Since", "Wed, 31 Dec 1969 00:00:00 GMT", 412, "")]
    public async Task ReadHandlerUsesBoundHeadersInsteadOfExecutionContext(string method, string name, string value, int status, string body)
    {
        using var mounted = new FileProviderBuilder().Mount("virtual", () => new MemoryProvider()).Build();
        var handler = new GetHandler(new WebDAVFileProvider(mounted), new FixedTagGenerator(), NullLogger<GetHandler>.Instance);
        var bindingContext = new DefaultHttpContext();
        bindingContext.Request.Headers[name] = value;
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = method;
        context.Request.Headers[name] = "ignored";
        var originalHeaders = context.Request.Headers;
        using var output = new MemoryStream();
        context.Response.Body = output;
        var path = WebDAVPath.Parse("virtual/data.bin");
        var result = method == "GET"
            ? await handler.HandleAsync(path, new GetHeaders(bindingContext.Request), TestContext.Current.CancellationToken)
            : await handler.HandleAsync(path, new HeadHeaders(bindingContext.Request), TestContext.Current.CancellationToken);

        await result.ExecuteAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(body, Encoding.UTF8.GetString(output.ToArray()));
        Assert.Same(originalHeaders, context.Request.Headers);
        Assert.Equal("ignored", context.Request.Headers[name].ToString());
        if (status == 206)
        {
            Assert.Equal("bytes 0-1/9", context.Response.Headers.ContentRange.ToString());
        }
    }

    [Theory]
    [InlineData("\"version\"", 206, "in")]
    [InlineData("\"other\"", 200, "in memory")]
    public async Task ReadHandlerUsesBoundIfRangeAndIgnoresUnboundConditions(string ifRange, int status, string body)
    {
        using var mounted = new FileProviderBuilder().Mount("virtual", () => new MemoryProvider()).Build();
        var handler = new GetHandler(new WebDAVFileProvider(mounted), new FixedTagGenerator(), NullLogger<GetHandler>.Instance);
        var bindingContext = new DefaultHttpContext();
        bindingContext.Request.Headers.Range = "bytes=0-1";
        bindingContext.Request.Headers.IfRange = ifRange;
        var headers = new GetHeaders(bindingContext.Request);
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "GET";
        context.Request.Headers.IfNoneMatch = "\"version\"";
        context.Request.Headers.IfRange = "\"ignored\"";
        using var output = new MemoryStream();
        context.Response.Body = output;

        var result = await handler.HandleAsync(WebDAVPath.Parse("virtual/data.bin"), headers, TestContext.Current.CancellationToken);
        await result.ExecuteAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(body, Encoding.UTF8.GetString(output.ToArray()));
        Assert.Equal("\"version\"", context.Request.Headers.IfNoneMatch.ToString());
        Assert.Equal("\"ignored\"", context.Request.Headers.IfRange.ToString());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task ReadHandlerRejectsWebDavIfWithoutLockManager(string method)
    {
        using var mounted = new FileProviderBuilder().Mount("virtual", () => new MemoryProvider()).Build();
        var handler = new GetHandler(new WebDAVFileProvider(mounted), new FixedTagGenerator(), NullLogger<GetHandler>.Instance);
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers["If"] = "(<opaquelocktoken:example>)";
        var path = WebDAVPath.Parse("virtual/data.bin");
        var result = method == "GET"
            ? await handler.HandleAsync(path, new GetHeaders(context.Request), TestContext.Current.CancellationToken)
            : await handler.HandleAsync(path, new HeadHeaders(context.Request), TestContext.Current.CancellationToken);
        await result.ExecuteAsync(context);
        Assert.Equal(StatusCodes.Status501NotImplemented, context.Response.StatusCode);
    }

    private sealed class FixedTagGenerator : IEntityTagGenerator
    {
        public Task<string?> GetEntityTagAsync(IFileInfo file, CancellationToken cancellationToken = default) => Task.FromResult<string?>("\"version\"");
    }

    private sealed class MetadataProvider : IFileProvider
    {
        public IFileInfo GetFileInfo(string subpath) => subpath == "data.bin" ? new MetadataFile() : new NotFoundFileInfo(subpath);
        public IDirectoryContents GetDirectoryContents(string subpath) => string.IsNullOrEmpty(subpath) ? new MetadataContents() : NotFoundDirectoryContents.Singleton;
        public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
    }

    private sealed class MetadataContents : IDirectoryContents
    {
        public bool Exists => true;
        public IEnumerator<IFileInfo> GetEnumerator() => ((IEnumerable<IFileInfo>)new IFileInfo[] { new MetadataFile() }).GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class MetadataFile : IFileInfo, IWebDAVProperties
    {
        private readonly MemoryFile _inner = new();
        public bool Exists => _inner.Exists;
        public long Length => _inner.Length;
        public string? PhysicalPath => null;
        public string Name => _inner.Name;
        public DateTimeOffset LastModified => _inner.LastModified;
        public bool IsDirectory => false;
        public Stream CreateReadStream() => _inner.CreateReadStream();
        public DateTimeOffset? CreationDate => DateTimeOffset.UnixEpoch;
        public DateTimeOffset? LastAccessTime => DateTimeOffset.UnixEpoch.AddDays(1);
        public DateTimeOffset? LastWriteTime => DateTimeOffset.UnixEpoch.AddDays(2);
        public FileAttributes? Attributes => FileAttributes.ReadOnly | FileAttributes.Archive;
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
