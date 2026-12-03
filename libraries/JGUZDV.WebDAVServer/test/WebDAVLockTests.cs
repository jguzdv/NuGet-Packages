using System.Net;
using System.Text;
using System.Xml.Linq;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVLockTests
{
    private static readonly XNamespace Dav = "DAV:";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LocksAreSharedBetweenServersAndCanBeRefreshedAndReleased()
    {
        await using var host = await LockHost.StartAsync();
        var token = await AcquireAsync(host.First, "/dav/files/file.txt", timeout: "Second-5");
        var discovery = await DiscoverAsync(host.Second, "/dav/files/file.txt");
        var active = Assert.Single(discovery.Descendants(Dav + "activelock"));
        Assert.Equal(token, active.Element(Dav + "locktoken")!.Element(Dav + "href")!.Value);
        Assert.Equal("/dav/files/file.txt", active.Element(Dav + "lockroot")!.Element(Dav + "href")!.Value);
        Assert.Equal("0", active.Element(Dav + "depth")!.Value);
        Assert.Equal("someone", active.Element(Dav + "owner")!.Value);

        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "blocked");
        Assert.Equal("original", File.ReadAllText(Path.Combine(host.Root, "file.txt")));
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed, "blocked", "(<opaquelocktoken:wrong>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "blocked", "(Not <opaquelocktoken:wrong>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "changed", $"(<opaquelocktoken:wrong>) (<{token}>)");
        Assert.Equal("changed", File.ReadAllText(Path.Combine(host.Root, "file.txt")));

        using (var refresh = await SendAsync(host.Second, "LOCK", "/dav/files/file.txt", condition: $"(<{token}>)", timeout: "Second-120"))
        {
            Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
            Assert.False(refresh.Headers.Contains("Lock-Token"));
            var xml = XDocument.Parse(await refresh.Content.ReadAsStringAsync(Cancellation));
            Assert.Equal("Second-60", xml.Descendants(Dav + "timeout").Single().Value);
        }
        host.Clock.Advance(TimeSpan.FromSeconds(6));
        Assert.Single((await DiscoverAsync(host.First, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/file.txt", HttpStatusCode.BadRequest);
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/file.txt", HttpStatusCode.Conflict, lockToken: "opaquelocktoken:wrong");
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/other.txt", HttpStatusCode.Conflict, lockToken: token);
        await ExpectAsync(host.Second, "UNLOCK", "/dav/files/file.txt", HttpStatusCode.NoContent, lockToken: token);
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "released");
        Assert.Empty((await DiscoverAsync(host.First, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
    }

    [Fact]
    public async Task ExpirationAndCacheNamespacesAreRespected()
    {
        await using var host = await LockHost.StartAsync();
        var token = await AcquireAsync(host.First, "/dav/files/file.txt", timeout: "unknown, Second-5, Infinite");
        await using var isolated = await host.AddServerAsync("other-namespace");
        await ExpectAsync(isolated.Client, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "independent namespace");
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "blocked");
        host.Clock.Advance(TimeSpan.FromSeconds(6));
        Assert.Empty((await DiscoverAsync(host.Second, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(host.Second, "LOCK", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed, condition: $"(<{token}>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "expired");
        var replacement = await AcquireAsync(host.Second, "/dav/files/file.txt");
        Assert.NotEqual(token, replacement);
    }

    [Fact]
    public async Task SharedLocksAllowEitherHolderButRejectExclusiveLocks()
    {
        await using var host = await LockHost.StartAsync();
        var first = await AcquireAsync(host.First, "/dav/files/file.txt", shared: true);
        var second = await AcquireAsync(host.Second, "/dav/files/file.txt", shared: true);
        Assert.NotEqual(first, second);
        Assert.Equal(2, (await DiscoverAsync(host.Second, "/dav/files/file.txt")).Descendants(Dav + "activelock").Count());
        await ExpectAsync(host.First, "LOCK", "/dav/files/file.txt", HttpStatusCode.Locked, LockBody());
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "first", $"(<{first}>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "second", $"(<{second}>)");
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/file.txt", HttpStatusCode.NoContent, lockToken: first);
        var remaining = Assert.Single((await DiscoverAsync(host.First, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
        Assert.Equal(second, remaining.Descendants(Dav + "locktoken").Single().Value);
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "still blocked");
    }

    [Fact]
    public async Task CollectionDepthAndParentMembershipLocksAreEnforced()
    {
        await using var host = await LockHost.StartAsync();
        var parent = await AcquireAsync(host.First, "/dav/files/tree", depth: "infinity");
        Assert.Single((await DiscoverAsync(host.Second, "/dav/files/tree/child.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(host.Second, "PUT", "/dav/files/tree/child.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(host.Second, "PUT", "/dav/files/tree/new.txt", HttpStatusCode.Created, "created", $"(<{parent}>)");
        await ExpectAsync(host.Second, "MKCOL", "/dav/files/tree/newdir", HttpStatusCode.Locked);
        await ExpectAsync(host.Second, "MKCOL", "/dav/files/tree/newdir", HttpStatusCode.Created, condition: $"(<{parent}>)");
        await ExpectAsync(host.Second, "LOCK", "/dav/files/tree/child.txt", HttpStatusCode.Locked, LockBody());
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/tree", HttpStatusCode.NoContent, lockToken: parent);

        var child = await AcquireAsync(host.First, "/dav/files/tree/child.txt");
        await ExpectAsync(host.Second, "LOCK", "/dav/files/tree", HttpStatusCode.Locked, LockBody(), depth: "infinity");
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/tree/child.txt", HttpStatusCode.NoContent, lockToken: child);
        var shallow = await AcquireAsync(host.First, "/dav/files/tree", depth: "0");
        Assert.Empty((await DiscoverAsync(host.Second, "/dav/files/tree/child.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(host.Second, "PUT", "/dav/files/tree/child.txt", HttpStatusCode.NoContent, "existing child");
        await ExpectAsync(host.Second, "PUT", "/dav/files/tree/another.txt", HttpStatusCode.Locked, "new child");
        var tagged = $"<{host.Second.BaseAddress}dav/files/tree> (<{shallow}>)";
        await ExpectAsync(host.Second, "PUT", "/dav/files/tree/another.txt", HttpStatusCode.Created, "new child", tagged);
    }

    [Fact]
    public async Task DeleteCopyAndMoveCheckAllAffectedResourcesAndCleanUpLocks()
    {
        await using var host = await LockHost.StartAsync();
        var child = await AcquireAsync(host.First, "/dav/files/tree/child.txt");
        await ExpectAsync(host.Second, "DELETE", "/dav/files/tree", HttpStatusCode.Locked);
        await ExpectAsync(host.Second, "COPY", "/dav/files/tree/child.txt", HttpStatusCode.Created, destination: "/dav/files/copy.txt");
        var destination = await AcquireAsync(host.First, "/dav/files/file.txt");
        await ExpectAsync(host.Second, "COPY", "/dav/files/copy.txt", HttpStatusCode.Locked, destination: "/dav/files/file.txt");
        var taggedDestination = $"<{host.Second.BaseAddress}dav/files/file.txt> (<{destination}>)";
        await ExpectAsync(host.Second, "COPY", "/dav/files/copy.txt", HttpStatusCode.NoContent,
            condition: taggedDestination, destination: "/dav/files/file.txt");
        await ExpectAsync(host.Second, "MOVE", "/dav/files/tree/child.txt", HttpStatusCode.Locked, destination: "/dav/files/moved.txt");
        await ExpectAsync(host.Second, "MOVE", "/dav/files/tree/child.txt", HttpStatusCode.Created,
            condition: $"(<{child}>)", destination: "/dav/files/moved.txt");
        Assert.False(File.Exists(Path.Combine(host.Root, "tree", "child.txt")));
        Assert.Equal("child", File.ReadAllText(Path.Combine(host.Root, "moved.txt")));
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/tree/child.txt", HttpStatusCode.Conflict, lockToken: child);
        Assert.Empty((await DiscoverAsync(host.First, "/dav/files/moved.txt")).Descendants(Dav + "activelock"));

        await ExpectAsync(host.Second, "DELETE", "/dav/files/file.txt", HttpStatusCode.NoContent, condition: $"(<{destination}>)");
        Assert.False(File.Exists(Path.Combine(host.Root, "file.txt")));
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.Created, "recreated");
        Assert.Empty((await DiscoverAsync(host.First, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
    }

    [Fact]
    public async Task IfListsEvaluateEntityTagsNegationAndTaggedResources()
    {
        await using var host = await LockHost.StartAsync();
        var token = await AcquireAsync(host.First, "/dav/files/file.txt");
        using var get = await host.First.GetAsync("/dav/files/file.txt", Cancellation);
        var etag = get.Headers.ETag!.ToString();
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed, "blocked", $"(<{token}> [\"wrong\"])");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed, "blocked", $"(Not <{token}>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed, "blocked",
            $"<http://different.example/dav/files/file.txt> (<{token}>)");
        await ExpectAsync(host.Second, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "matched", $"(<{token}> [{etag}])");
        Assert.Equal("matched", File.ReadAllText(Path.Combine(host.Root, "file.txt")));
    }

    [Fact]
    public async Task NewFilesValidationAndEncodedPathsAreSupported()
    {
        await using var host = await LockHost.StartAsync();
        var created = await AcquireAsync(host.First, "/dav/files/new%20file.txt", expected: HttpStatusCode.Created);
        Assert.True(File.Exists(Path.Combine(host.Root, "new file.txt")));
        Assert.Equal(0, new FileInfo(Path.Combine(host.Root, "new file.txt")).Length);
        var tagged = $"<{host.Second.BaseAddress}dav/files/new%20file.txt> (<{created}>)";
        await ExpectAsync(host.Second, "PUT", "/dav/files/new%20file.txt", HttpStatusCode.NoContent, "encoded", tagged);
        Assert.Equal("encoded", File.ReadAllText(Path.Combine(host.Root, "new file.txt")));
        await ExpectAsync(host.Second, "LOCK", "/dav/files/missing/child", HttpStatusCode.Conflict, LockBody());
        await ExpectAsync(host.Second, "LOCK", "/dav/readonly/new", HttpStatusCode.Forbidden, LockBody());
        await ExpectAsync(host.Second, "LOCK", "/dav/files/file.txt", HttpStatusCode.BadRequest, "<lockinfo xmlns=\"DAV:\"/>");
        await ExpectAsync(host.Second, "LOCK", "/dav/files/file.txt", HttpStatusCode.BadRequest, LockBody(), depth: "1");
        await ExpectAsync(host.Second, "LOCK", "/dav/files/file.txt", HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task ConcurrentAcquisitionsInOneServerGrantOnlyOneExclusiveLock()
    {
        await using var host = await LockHost.StartAsync();
        var requests = Enumerable.Range(0, 12).Select(_ => SendAsync(host.First, "LOCK", "/dav/files/file.txt", LockBody(), depth: "0"));
        var responses = await Task.WhenAll(requests);
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Equal(11, responses.Count(response => response.StatusCode == HttpStatusCode.Locked));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    private static string LockBody(bool shared = false) =>
        $"<lockinfo xmlns=\"DAV:\"><lockscope><{(shared ? "shared" : "exclusive")}/></lockscope><locktype><write/></locktype><owner>someone</owner></lockinfo>";

    private static async Task<string> AcquireAsync(HttpClient client, string path, bool shared = false, string depth = "0",
        string? timeout = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await SendAsync(client, "LOCK", path, LockBody(shared), depth: depth, timeout: timeout);
        Assert.Equal(expected, response.StatusCode);
        var header = Assert.Single(response.Headers.GetValues("Lock-Token"));
        var token = header[1..^1];
        Assert.StartsWith("opaquelocktoken:", token);
        var xml = XDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal(Dav + "prop", xml.Root!.Name);
        Assert.Equal(token, xml.Descendants(Dav + "locktoken").Single().Value);
        return token;
    }

    private static async Task<XDocument> DiscoverAsync(HttpClient client, string path)
    {
        using var response = await SendAsync(client, "PROPFIND", path,
            "<propfind xmlns=\"DAV:\"><prop><lockdiscovery/><supportedlock/></prop></propfind>", depth: "0");
        Assert.Equal((HttpStatusCode)207, response.StatusCode);
        return XDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static async Task ExpectAsync(HttpClient client, string method, string path, HttpStatusCode expected,
        string? body = null, string? condition = null, string? depth = null, string? timeout = null, string? lockToken = null, string? destination = null)
    {
        using var response = await SendAsync(client, method, path, body, condition, depth, timeout, lockToken, destination);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, string? body = null,
        string? condition = null, string? depth = null, string? timeout = null, string? lockToken = null, string? destination = null)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, method == "PUT" ? "text/plain" : "application/xml");
        if (condition is not null) request.Headers.TryAddWithoutValidation("If", condition);
        if (depth is not null) request.Headers.Add("Depth", depth);
        if (timeout is not null) request.Headers.Add("Timeout", timeout);
        if (lockToken is not null) request.Headers.Add("Lock-Token", "<" + lockToken + ">");
        if (destination is not null) request.Headers.Add("Destination", new Uri(client.BaseAddress!, destination).AbsoluteUri);
        return await client.SendAsync(request, Cancellation);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        internal void Advance(TimeSpan value) => _now += value;
    }

    private sealed class Server(WebApplication app, HttpClient client) : IAsyncDisposable
    {
        internal HttpClient Client => client;
        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    private sealed class LockHost : IAsyncDisposable
    {
        internal string Root { get; } = Path.Combine(Path.GetTempPath(), "webdav-lock-" + Guid.NewGuid());
        internal ManualTimeProvider Clock { get; } = new();
        private readonly IDistributedCache _cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        private readonly List<Server> _servers = [];
        internal HttpClient First => _servers[0].Client;
        internal HttpClient Second => _servers[1].Client;

        internal static async Task<LockHost> StartAsync()
        {
            var host = new LockHost();
            Directory.CreateDirectory(Path.Combine(host.Root, "tree"));
            File.WriteAllText(Path.Combine(host.Root, "file.txt"), "original");
            File.WriteAllText(Path.Combine(host.Root, "tree", "child.txt"), "child");
            try
            {
                host._servers.Add(await host.AddServerAsync());
                host._servers.Add(await host.AddServerAsync());
                return host;
            }
            catch
            {
                await host.DisposeAsync();
                throw;
            }
        }

        internal async Task<Server> AddServerAsync(string cacheKey = "test-webdav-locks")
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton(_cache);
            builder.Services.AddSingleton<TimeProvider>(Clock);
            builder.Services.AddWebDAVServer()
                .AddFileProvider(files =>
                {
                    files.MountWritablePhysicalDirectory("/files", Root)
                        .MountPhysicalDirectory("/readonly", Root);
                })
                .AddClass2Support();
            builder.Services.Configure<WebDAVServerOptions>(options =>
            {
                options.LockCacheKey = cacheKey;
                options.LockTimeout = TimeSpan.FromSeconds(60);
            });
            var app = builder.Build();
            app.MapWebDav("/dav");
            await app.StartAsync(Cancellation);
            return new Server(app, new HttpClient { BaseAddress = new Uri(app.Urls.Single()) });
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var server in _servers) await server.DisposeAsync();
            Directory.Delete(Root, recursive: true);
        }
    }
}
