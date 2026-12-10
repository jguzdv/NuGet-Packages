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
using Microsoft.Extensions.Logging.Abstractions;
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

        const string patch = "<propertyupdate xmlns='DAV:' xmlns:t='urn:test'><set><prop><t:note>locked</t:note></prop></set></propertyupdate>";
        await ExpectAsync(host.Second, "PROPPATCH", "/dav/files/file.txt", HttpStatusCode.Locked, patch);
        Assert.False(File.Exists(Path.Combine(host.Root, "file.txt.webdavprops")));
        await ExpectAsync(host.Second, "PROPPATCH", "/dav/files/file.txt", HttpStatusCode.MultiStatus, patch, $"(<{token}>)");
        Assert.True(File.Exists(Path.Combine(host.Root, "file.txt.webdavprops")));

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
    public async Task PhysicalPathsIsolateUsersAndShareLocksAcrossAliases()
    {
        await using var host = await LockHost.StartAsync();
        var otherRoot = Path.Combine(host.Root, "other-user");
        Directory.CreateDirectory(Path.Combine(otherRoot, "tree"));
        File.WriteAllText(Path.Combine(otherRoot, "file.txt"), "other");
        File.WriteAllText(Path.Combine(otherRoot, "tree", "child.txt"), "other child");
        await using var other = await host.AddServerAsync(root: otherRoot);

        var first = await AcquireAsync(host.First, "/dav/files/file.txt");
        Assert.Empty((await DiscoverAsync(other.Client, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
        var second = await AcquireAsync(other.Client, "/dav/files/file.txt");
        Assert.NotEqual(first, second);
        Assert.Single((await DiscoverAsync(host.Second, "/dav/alias/file.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(host.Second, "PUT", "/dav/alias/file.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(other.Client, "PUT", "/dav/files/file.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(host.Second, "PUT", "/dav/alias/file.txt", HttpStatusCode.NoContent, "changed", $"(<{first}>)");
        await ExpectAsync(host.First, "DELETE", "/dav/files/file.txt", HttpStatusCode.NoContent, condition: $"(<{first}>)");
        Assert.Single((await DiscoverAsync(other.Client, "/dav/files/file.txt")).Descendants(Dav + "activelock"));
        await ExpectAsync(other.Client, "UNLOCK", "/dav/files/file.txt", HttpStatusCode.NoContent, lockToken: second);

        var tree = await AcquireAsync(host.First, "/dav/files/tree", depth: "infinity");
        await ExpectAsync(host.Second, "PUT", "/dav/alias/tree/child.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(other.Client, "PUT", "/dav/files/tree/child.txt", HttpStatusCode.NoContent, "independent");
        await ExpectAsync(host.Second, "PUT", "/dav/alias/tree/new.txt", HttpStatusCode.Created, "new", $"(<{tree}>)");
        await ExpectAsync(host.Second, "UNLOCK", "/dav/alias/tree", HttpStatusCode.NoContent, lockToken: tree);

        var parentPath = "/dav/parent/" + Uri.EscapeDataString(Path.GetFileName(host.Root));
        var parent = await AcquireAsync(host.First, parentPath);
        await ExpectAsync(host.Second, "PUT", "/dav/files/new-root-file.txt", HttpStatusCode.Locked, "blocked");
        var tagged = $"<{host.Second.BaseAddress}{parentPath.TrimStart('/')}> (<{parent}>)";
        await ExpectAsync(host.Second, "PUT", "/dav/files/new-root-file.txt", HttpStatusCode.Created, "created", tagged);
        await ExpectAsync(host.First, "UNLOCK", parentPath, HttpStatusCode.NoContent, lockToken: parent);
    }

    [Fact]
    public async Task RequestScopedMountsSeparateUsersAtTheSameUrl()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-users-" + Guid.NewGuid());
        var firstRoot = Path.Combine(root, "first");
        var secondRoot = Path.Combine(root, "second");
        Directory.CreateDirectory(firstRoot);
        Directory.CreateDirectory(secondRoot);
        File.WriteAllText(Path.Combine(firstRoot, "file.txt"), "first");
        File.WriteAllText(Path.Combine(secondRoot, "file.txt"), "second");
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.Mount("/home", services =>
            {
                var context = services.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext!;
                var userRoot = context.Request.Headers["X-Test-User"] == "first" ? firstRoot : secondRoot;
                return new WritablePhysicalFileProvider(userRoot);
            })).AddClass2Support();
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            await app.StartAsync(Cancellation);
            using var first = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var second = new HttpClient { BaseAddress = first.BaseAddress };
            first.DefaultRequestHeaders.Add("X-Test-User", "first");
            second.DefaultRequestHeaders.Add("X-Test-User", "second");

            var firstToken = await AcquireAsync(first, "/dav/home/file.txt");
            Assert.Empty((await DiscoverAsync(second, "/dav/home/file.txt")).Descendants(Dav + "activelock"));
            await ExpectAsync(second, "LOCK", "/dav/home/file.txt", HttpStatusCode.PreconditionFailed, condition: $"(<{firstToken}>)");
            await ExpectAsync(second, "UNLOCK", "/dav/home/file.txt", HttpStatusCode.Conflict, lockToken: firstToken);
            var secondToken = await AcquireAsync(second, "/dav/home/file.txt");
            await ExpectAsync(first, "PUT", "/dav/home/file.txt", HttpStatusCode.Locked, "blocked");
            await ExpectAsync(second, "PUT", "/dav/home/file.txt", HttpStatusCode.NoContent, "changed", $"(<{secondToken}>)");
            await ExpectAsync(first, "UNLOCK", "/dav/home/file.txt", HttpStatusCode.NoContent, lockToken: firstToken);
            await ExpectAsync(second, "PUT", "/dav/home/file.txt", HttpStatusCode.Locked, "still blocked");
            Assert.Equal("first", File.ReadAllText(Path.Combine(firstRoot, "file.txt")));
            Assert.Equal("changed", File.ReadAllText(Path.Combine(secondRoot, "file.txt")));
            await ExpectAsync(first, "LOCK", "/dav", HttpStatusCode.NotImplemented, LockBody());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task InvalidPhysicalPathsReturnUnsupportedForLocking()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddWebDAVServer().AddFileProvider(files => files.Mount("/invalid", services =>
        {
            var context = services.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext!;
            var path = context.Request.Headers["X-Test-Path"] == "relative" ? "relative.txt" : Path.Combine(Path.GetTempPath(), "bad\0path");
            return new InvalidPathProvider(path);
        })).AddClass2Support();
        await using var app = builder.Build();
        app.MapWebDav("/dav");
        await app.StartAsync(Cancellation);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        foreach (var pathType in new[] { "relative", "invalid" })
        {
            client.DefaultRequestHeaders.Remove("X-Test-Path");
            client.DefaultRequestHeaders.Add("X-Test-Path", pathType);
            await ExpectAsync(client, "LOCK", "/dav/invalid/file.txt", HttpStatusCode.NotImplemented, LockBody());
            await ExpectAsync(client, "PUT", "/dav/invalid/file.txt", HttpStatusCode.NotImplemented, "blocked");
        }
    }

    [Fact]
    public async Task ImpersonatedMountSharesPhysicalLockIdentity()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await using var host = await LockHost.StartAsync();
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        await using var impersonated = await host.AddServerAsync(impersonation: identity.AccessToken);
        var tree = await AcquireAsync(host.First, "/dav/files/tree", depth: "infinity");
        await ExpectAsync(impersonated.Client, "PUT", "/dav/files/tree/child.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(impersonated.Client, "PUT", "/dav/files/tree/new.txt", HttpStatusCode.Created, "created", $"(<{tree}>)");
        await ExpectAsync(impersonated.Client, "UNLOCK", "/dav/files/tree", HttpStatusCode.NoContent, lockToken: tree);
        await ExpectAsync(impersonated.Client, "LOCK", "/dav/files", HttpStatusCode.NotImplemented, LockBody(), depth: "infinity");
        var created = await AcquireAsync(impersonated.Client, "/dav/files/locked-new.txt", expected: HttpStatusCode.Created);
        await ExpectAsync(host.First, "PUT", "/dav/files/locked-new.txt", HttpStatusCode.Locked, "blocked");
        await ExpectAsync(host.First, "UNLOCK", "/dav/files/locked-new.txt", HttpStatusCode.NoContent, lockToken: created);
    }

    [Fact]
    public async Task ActiveLegacyLogicalLocksFailClosedUntilExpired()
    {
        await using var host = await LockHost.StartAsync();
        var legacy = new[] { new { Path = "files/file.txt", Href = "/dav/files/file.txt", Token = "opaquelocktoken:legacy", Shared = false, InfiniteDepth = false, OwnerXml = (string?)null, ExpiresAt = host.Clock.GetUtcNow().AddSeconds(5) } };
        await host.Cache.SetAsync("test-webdav-locks", System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(legacy),
            new DistributedCacheEntryOptions(), Cancellation);

        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.InternalServerError, "blocked");
        Assert.Equal("original", File.ReadAllText(Path.Combine(host.Root, "file.txt")));
        host.Clock.Advance(TimeSpan.FromSeconds(6));
        await ExpectAsync(host.First, "PUT", "/dav/files/file.txt", HttpStatusCode.NoContent, "expired");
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

        await ExpectAsync(host.Second, "DELETE", "/dav/files/file.txt", HttpStatusCode.NoContent);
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
            foreach (var response in responses)
            {
                response.Dispose();
            }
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
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, method == "PUT" ? "text/plain" : "application/xml");
        }

        if (condition is not null)
        {
            request.Headers.TryAddWithoutValidation("If", condition);
        }

        if (depth is not null)
        {
            request.Headers.Add("Depth", depth);
        }

        if (timeout is not null)
        {
            request.Headers.Add("Timeout", timeout);
        }

        if (lockToken is not null)
        {
            request.Headers.Add("Lock-Token", "<" + lockToken + ">");
        }

        if (destination is not null)
        {
            request.Headers.Add("Destination", new Uri(client.BaseAddress!, destination).AbsoluteUri);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private sealed class InvalidPathProvider(string path) : Microsoft.Extensions.FileProviders.IFileProvider
    {
        public Microsoft.Extensions.FileProviders.IFileInfo GetFileInfo(string subpath) => new InvalidPathFile(path);
        public Microsoft.Extensions.FileProviders.IDirectoryContents GetDirectoryContents(string subpath) => Microsoft.Extensions.FileProviders.NotFoundDirectoryContents.Singleton;
        public Microsoft.Extensions.Primitives.IChangeToken Watch(string filter) => Microsoft.Extensions.FileProviders.NullChangeToken.Singleton;
    }

    private sealed class InvalidPathFile(string path) : Microsoft.Extensions.FileProviders.IFileInfo
    {
        public bool Exists => true;
        public long Length => 0;
        public string PhysicalPath => path;
        public string Name => "file.txt";
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => false;
        public Stream CreateReadStream() => Stream.Null;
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
        internal IDistributedCache Cache => _cache;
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

        internal async Task<Server> AddServerAsync(string cacheKey = "test-webdav-locks", string? root = null,
            Microsoft.Win32.SafeHandles.SafeAccessTokenHandle? impersonation = null)
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton(_cache);
            builder.Services.AddSingleton<TimeProvider>(Clock);
            builder.Services.AddWebDAVServer()
                .AddFileProvider(files =>
                {
                    if (impersonation is not null)
                    {
                        files.Mount("/files", () => OperatingSystem.IsWindows()
                            ? new WindowsImpersonatingFileProvider(impersonation, () => new WritablePhysicalFileProvider(root ?? Root), NullLogger<WindowsImpersonatingFileProvider>.Instance)
                            : throw new PlatformNotSupportedException());
                    }
                    else
                    {
                        files.MountWritablePhysicalDirectory("/files", root ?? Root);
                    }
                    files.MountWritablePhysicalDirectory("/alias", root ?? Root)
                        .MountPhysicalDirectory("/readonly", root ?? Root)
                        .MountWritablePhysicalDirectory("/parent", Path.GetDirectoryName(root ?? Root)!);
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
            foreach (var server in _servers)
            {
                await server.DisposeAsync();
            }

            Directory.Delete(Root, recursive: true);
        }
    }
}
