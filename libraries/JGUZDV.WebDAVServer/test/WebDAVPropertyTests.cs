using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVPropertyTests
{
    [Fact]
    public async Task PhysicalPropertiesAndUserAgentPolicyAgreeWithGet()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-properties-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "file.txt");
            await File.WriteAllTextAsync(file, "first", TestContext.Current.CancellationToken);
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.MountPhysicalDirectory("/files", root));
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            var token = TestContext.Current.CancellationToken;
            await app.StartAsync(token);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            XNamespace dav = "DAV:";
            XNamespace microsoft = "urn:schemas-microsoft-com:";

            var standard = await FindAsync(client, "/dav/files/file.txt", null, null, token);
            Assert.Empty(standard.Descendants(microsoft + "Win32CreationTime"));
            Assert.Equal(new DateTimeOffset(File.GetCreationTimeUtc(file)), DateTimeOffset.Parse(standard.Descendants(dav + "creationdate").Single().Value, CultureInfo.InvariantCulture));
            Assert.Single(standard.Descendants(dav + "lockdiscovery"));
            Assert.Empty(standard.Descendants(dav + "supportedlock").Single().Elements());
            var tag = standard.Descendants(dav + "getetag").Single().Value;
            Assert.StartsWith("W/\"", tag);
            using var get = await client.GetAsync("/dav/files/file.txt", token);
            Assert.Equal(tag, get.Headers.ETag!.ToString());
            using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/dav/files/file.txt"), token);
            Assert.Equal(tag, head.Headers.ETag!.ToString());
            using var range = new HttpRequestMessage(HttpMethod.Get, "/dav/files/file.txt");
            range.Headers.Range = new RangeHeaderValue(0, 0);
            range.Headers.TryAddWithoutValidation("If-Range", tag);
            using var rangeResponse = await client.SendAsync(range, token);
            Assert.Equal(HttpStatusCode.OK, rangeResponse.StatusCode);
            Assert.Equal("first", await rangeResponse.Content.ReadAsStringAsync(token));
            using var conditional = new HttpRequestMessage(HttpMethod.Get, "/dav/files/file.txt");
            conditional.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(tag));
            using var notModified = await client.SendAsync(conditional, token);
            Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
            await File.WriteAllTextAsync(file, "second", token);
            var changed = await FindAsync(client, "/dav/files/file.txt", null, null, token);
            Assert.NotEqual(tag, changed.Descendants(dav + "getetag").Single().Value);

            var microsoftAll = await FindAsync(client, "/dav/files/file.txt", null, "Microsoft-WebDAV-MiniRedir/10.0", token);
            Assert.Single(microsoftAll.Descendants(microsoft + "Win32CreationTime"));
            var explicitProp = await FindAsync(client, "/dav/files/file.txt", "<propfind xmlns=\"DAV:\" xmlns:z=\"urn:schemas-microsoft-com:\"><prop><z:Win32CreationTime/></prop></propfind>", null, token);
            Assert.Single(explicitProp.Descendants(microsoft + "Win32CreationTime"));
            var included = await FindAsync(client, "/dav/files/file.txt", "<propfind xmlns=\"DAV:\" xmlns:z=\"urn:schemas-microsoft-com:\"><allprop/><include><z:Win32CreationTime/></include></propfind>", null, token);
            Assert.Single(included.Descendants(microsoft + "Win32CreationTime"));
            var names = await FindAsync(client, "/dav/files/file.txt", "<propfind xmlns=\"DAV:\"><propname/></propfind>", null, token);
            Assert.Single(names.Descendants(microsoft + "Win32CreationTime"));
            var directory = await FindAsync(client, "/dav/files", null, null, token);
            Assert.Equal("httpd/unix-directory", directory.Descendants(dav + "getcontenttype").Single().Value);
            Assert.Empty(directory.Descendants(dav + "getcontentlength"));
            Assert.Empty(directory.Descendants(dav + "creationdate"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ConfiguredPrefixAndMetadataDetermineWeakEntityTags()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-etag-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "file.bin");
            var bytes = Encoding.ASCII.GetBytes("abcdefghij");
            var timestamp = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            await File.WriteAllBytesAsync(file, bytes, TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(file, timestamp);
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.Configure<WebDAVServerOptions>(options => options.EntityTagPrefixBytes = 4);
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.MountPhysicalDirectory("/files", root));
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            var token = TestContext.Current.CancellationToken;
            await app.StartAsync(token);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            XNamespace dav = "DAV:";
            async Task<string> Tag() => (await FindAsync(client, "/dav/files/file.bin", "<propfind xmlns=\"DAV:\"><prop><getetag/></prop></propfind>", null, token)).Descendants(dav + "getetag").Single().Value;
            var initial = await Tag();
            bytes[4] = (byte)'X';
            await File.WriteAllBytesAsync(file, bytes, token);
            File.SetLastWriteTimeUtc(file, timestamp);
            Assert.Equal(initial, await Tag());
            bytes[3] = (byte)'Y';
            await File.WriteAllBytesAsync(file, bytes, token);
            File.SetLastWriteTimeUtc(file, timestamp);
            var changedPrefix = await Tag();
            Assert.NotEqual(initial, changedPrefix);
            File.SetLastWriteTimeUtc(file, timestamp.AddSeconds(1));
            var changedTime = await Tag();
            Assert.NotEqual(changedPrefix, changedTime);
            await File.WriteAllBytesAsync(file, bytes.Concat(new byte[] { 1 }).ToArray(), token);
            File.SetLastWriteTimeUtc(file, timestamp.AddSeconds(1));
            Assert.NotEqual(changedTime, await Tag());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task CustomPropertiesAndLockDiscoveryAreExposed()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddScoped<IEntityTagGenerator, TestEntityTagGenerator>();
        builder.Services.AddScoped<IWebDAVLockDiscovery, TestLocks>();
        builder.Services.Configure<WebDAVServerOptions>(options => options.SupportedLocks.Add(WebDAVLockScope.Exclusive));
        builder.Services.AddWebDAVServer().AddFileProvider(files => files.Mount("/virtual", () => new TestProvider()));
        await using var app = builder.Build();
        app.MapWebDav("/dav");
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var xml = await FindAsync(client, "/dav/virtual/item", null, null, token);
        XNamespace dav = "DAV:";
        Assert.Equal("\"virtual-v1\"", xml.Descendants(dav + "getetag").Single().Value);
        Assert.Equal(DateTimeOffset.UnixEpoch, DateTimeOffset.Parse(xml.Descendants(dav + "creationdate").Single().Value, CultureInfo.InvariantCulture));
        Assert.Single(xml.Descendants(dav + "lockdiscovery").Single().Elements(dav + "activelock"));
        Assert.Single(xml.Descendants(dav + "activelock").Single().Descendants(dav + "exclusive"));
        Assert.Single(xml.Descendants(dav + "supportedlock").Single().Descendants(dav + "exclusive"));
        var partial = await FindAsync(client, "/dav/virtual/item", "<propfind xmlns=\"DAV:\" xmlns:z=\"urn:schemas-microsoft-com:\"><prop><z:Win32CreationTime/><z:Win32LastAccessTime/><z:Win32LastModifiedTime/><z:Win32FileAttributes/></prop></propfind>", null, token);
        XNamespace microsoft = "urn:schemas-microsoft-com:";
        var stats = partial.Descendants(dav + "propstat").ToArray();
        Assert.Equal("HTTP/1.1 200 OK", stats[0].Element(dav + "status")!.Value);
        Assert.Equal("Thu, 01 Jan 1970 00:00:00 GMT", stats[0].Descendants(microsoft + "Win32CreationTime").Single().Value);
        Assert.Equal("HTTP/1.1 404 Not Found", stats[1].Element(dav + "status")!.Value);
        Assert.Single(stats[1].Descendants(microsoft + "Win32LastAccessTime"));
        Assert.Single(stats[1].Descendants(microsoft + "Win32LastModifiedTime"));
        Assert.Single(stats[1].Descendants(microsoft + "Win32FileAttributes"));
        using var get = await client.GetAsync("/dav/virtual/item", token);
        Assert.Equal("\"virtual-v1\"", get.Headers.ETag!.ToString());
        Assert.Equal("test", await get.Content.ReadAsStringAsync(token));
        using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/dav/virtual/item"), token);
        Assert.Equal("\"virtual-v1\"", head.Headers.ETag!.ToString());
    }

    [Fact]
    public async Task CustomAllPropSelectionDoesNotFilterExplicitPropertiesOrPropName()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddScoped<IEntityTagGenerator, TestEntityTagGenerator>();
        builder.Services.AddScoped<IAllPropNameProvider, NameOnlyPolicy>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddWebDAVServer()
            .AddFileProvider(files => files.Mount("/virtual", () => new TestProvider()))
            .AddClass2Support();
        await using var app = builder.Build();
        app.MapWebDav("/dav");
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        XNamespace dav = "DAV:";
        var all = await FindAsync(client, "/dav/virtual/item", null, "Microsoft-WebDAV-MiniRedir/10.0", token);
        var properties = all.Descendants(dav + "prop").Single().Elements().ToArray();
        Assert.Equal(dav + "displayname", Assert.Single(properties).Name);
        var explicitRequest = await FindAsync(client, "/dav/virtual/item", "<propfind xmlns=\"DAV:\"><prop><getetag/><lockdiscovery/></prop></propfind>", null, token);
        var stats = explicitRequest.Descendants(dav + "propstat").ToArray();
        Assert.Equal("\"virtual-v1\"", stats[0].Descendants(dav + "getetag").Single().Value);
        Assert.Equal(2, stats.Length);
        Assert.Equal("HTTP/1.1 200 OK", stats[0].Element(dav + "status")!.Value);
        Assert.Equal("HTTP/1.1 404 Not Found", stats[1].Element(dav + "status")!.Value);
        Assert.Single(stats[1].Descendants(dav + "lockdiscovery"));
        var names = await FindAsync(client, "/dav/virtual/item", "<propfind xmlns=\"DAV:\"><propname/></propfind>", null, token);
        Assert.Single(names.Descendants(dav + "getetag"));
    }

    private sealed class NameOnlyPolicy : IAllPropNameProvider
    {
        public IEnumerable<XmlQualifiedName> GetNames(IReadOnlyCollection<XmlQualifiedName> available) =>
            available.Where(name => name.Namespace == "DAV:" && name.Name == "displayname");
    }

    private static async Task<XDocument> FindAsync(HttpClient client, string path, string? body, string? agent, CancellationToken token)
    {
        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), path);
        request.Headers.Add("Depth", "0");
        if (agent is not null)
        {
            request.Headers.UserAgent.ParseAdd(agent);
        }
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
        }
        using var response = await client.SendAsync(request, token);
        Assert.Equal((HttpStatusCode)207, response.StatusCode);
        return XDocument.Parse(await response.Content.ReadAsStringAsync(token));
    }

    private sealed class TestProvider : IFileProvider
    {
        public IFileInfo GetFileInfo(string subpath) => subpath == "item" ? new TestFile() : new NotFoundFileInfo(subpath);
        public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;
        public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
    }

    private sealed class TestFile : IFileInfo, IWebDAVProperties
    {
        public bool Exists => true;
        public long Length => 4;
        public string? PhysicalPath => null;
        public string Name => "item";
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => false;
        public DateTimeOffset? CreationDate => DateTimeOffset.UnixEpoch;
        public DateTimeOffset? LastAccessTime => null;
        public DateTimeOffset? LastWriteTime => null;
        public FileAttributes? Attributes => null;
        public Stream CreateReadStream() => new MemoryStream(Encoding.UTF8.GetBytes("test"));
    }

    private sealed class TestEntityTagGenerator : IEntityTagGenerator
    {
        public async Task<string?> GetEntityTagAsync(IFileInfo file, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            return file.Name == "item" ? "\"virtual-v1\"" : null;
        }
    }

    private sealed class TestLocks : IWebDAVLockDiscovery
    {
        public Task<IReadOnlyList<ActiveLock>?> GetActiveLocksAsync(string path, CancellationToken cancellationToken = default)
        {
            Assert.Equal("virtual/item", path);
            IReadOnlyList<ActiveLock> locks = [new ActiveLock
            {
                LockScope = new LockScope { Item = new object(), ItemElementName = LockScopeChoice.Exclusive },
                LockType = new LockType { Item = new object() },
                Depth = ActiveLockDepth.Item0,
                LockRoot = new LockRoot { Href = "/dav/virtual/item" }
            }];
            return Task.FromResult<IReadOnlyList<ActiveLock>?>(locks);
        }
    }
}
