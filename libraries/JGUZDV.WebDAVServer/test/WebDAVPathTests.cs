using System.Net;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVPathTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("///", "")]
    [InlineData(".", "")]
    [InlineData("%2e", "")]
    [InlineData("./a", "a")]
    [InlineData("a/./b", "a/b")]
    [InlineData("a/.", "a")]
    [InlineData("a/%2E/b", "a/b")]
    [InlineData("a%2F.%2Fb", "a/b")]
    [InlineData(".hidden/file.name/...", ".hidden/file.name/...")]
    [InlineData("/docs//draft/../hello%20world.txt/", "docs/hello world.txt")]
    [InlineData("a/./b/../../c", "c")]
    [InlineData("a/..", "")]
    [InlineData("a/%2e%2E/b", "b")]
    [InlineData("a%2fb%2Fc", "a/b/c")]
    [InlineData("a%2F..%2Fb", "b")]
    [InlineData("file+name%2B.txt", "file+name+.txt")]
    [InlineData("%E2%82%AC.txt", "\u20ac.txt")]
    [InlineData("%252e%252e/file", "%2e%2e/file")]
    [InlineData("%252F/file", "%2F/file")]
    [InlineData("%25file", "%file")]
    [InlineData("%23name%3F.txt", "#name?.txt")]
    public void NormalizesEncodedPaths(string input, string expected)
    {
        var path = WebDAVPath.Parse(input);

        Assert.Equal(expected, path.Value);
        Assert.Equal(expected, path.ToString());
        Assert.Equal(WebDAVPath.Parse(input), path);
        Assert.True(WebDAVPath.TryParse(input, out var parsed));
        Assert.Equal(path, parsed);
    }

    [Fact]
    public void DefaultValueRepresentsRoot()
    {
        WebDAVPath path = default;
        var parsedRoot = WebDAVPath.Parse("");

        Assert.Equal(string.Empty, path.Value);
        Assert.Equal(string.Empty, path.ToString());
        Assert.Null(path.Parent);
        Assert.Equal(parsedRoot, path);
        Assert.Equal(parsedRoot.GetHashCode(), path.GetHashCode());
        Assert.Equal(path, new WebDAVPath());
        Assert.Equal(path, WebDAVPath.Parse("child").Parent);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("/", null)]
    [InlineData("child", "")]
    [InlineData("parent/child", "parent")]
    [InlineData("/a//b/../child/", "a")]
    [InlineData("a%2Fb%2Fc", "a/b")]
    [InlineData("%252F/%25file/child", "%2F/%file")]
    public void GetsParentOfNormalizedPath(string input, string? expected)
    {
        var parent = WebDAVPath.Parse(input).Parent;

        if (expected is null)
        {
            Assert.Null(parent);
        }
        else
        {
            Assert.Equal(expected, Assert.IsType<WebDAVPath>(parent).Value);
        }
    }

    [Theory]
    [InlineData("..")]
    [InlineData("/../file")]
    [InlineData("a/../../file")]
    [InlineData("%2E%2e/file")]
    [InlineData("a%2f..%2f..%2ffile")]
    [InlineData("a\\file")]
    [InlineData("a%5cfile")]
    [InlineData("a%00file")]
    [InlineData("a\0file")]
    [InlineData("a%0D%0Afile")]
    [InlineData("a%")]
    [InlineData("a%2")]
    [InlineData("a%GG")]
    public void RejectsInvalidPaths(string input)
    {
        Assert.Throws<ArgumentException>(() => WebDAVPath.Parse(input));
        Assert.False(WebDAVPath.TryParse(input, out var parsed));
        Assert.Equal(default, parsed);
    }

    [Fact]
    public void RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => WebDAVPath.Parse(null!));
        Assert.False(WebDAVPath.TryParse(null, out var parsed));
        Assert.Equal(default, parsed);
    }

    [Fact]
    public async Task MinimalApiBindingNormalizesTheRouteValue()
    {
        await using var app = await StartApplicationAsync();
        using var client = new HttpClient();
        (string Target, string Expected)[] cases =
        [
            ("/dav", ""),
            ("/dav/", ""),
            ("/dav///", ""),
            ("/dav/a%2F.%2Fb", "a/b"),
            ("/dav/a%2F%252e%2Fb", "a/b"),
            ("/dav/.hidden/file.name/...", ".hidden/file.name/..."),
            ("/dav/a//b/../file%20name/", "a/file name"),
            ("/dav/a/%2e%2e/b?ignored=/other/path", "b"),
            ("/dav/a%2Fb%2fc", "a/b/c"),
            ("/dav/a%2F..%2Fb", "b"),
            ("/dav/%252F/file", "file"),
            ("/dav/file+name%2B.txt", "file+name+.txt"),
            ("/dav/%E2%82%AC.txt", "\u20ac.txt"),
            ("/dav/%23name%3F.txt?query=value", "#name?.txt")
        ];

        foreach (var (target, expected) in cases)
        {
            using var response = await client.GetAsync(CreateUri(app, target), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expected, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task MinimalApiBindingReturnsBadRequestForInvalidPaths()
    {
        await using var app = await StartApplicationAsync();
        using var client = new HttpClient();
        string[] paths = ["%252e%252e/file", "%25file", "a%2F..%2F..%2Ffile", "a%5Cfile", "a%00file", "a%0D%0Afile", "a%", "a%GG"];

        foreach (var path in paths)
        {
            using var response = await client.GetAsync(CreateUri(app, "/dav/" + path), TestContext.Current.CancellationToken);
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{path}: expected BadRequest, got {response.StatusCode}");
        }

        // Kestrel removes decoded dot segments before routing, so these escape the mapped prefix.
        foreach (var path in new[] { "../file", "a/../../file", "%2e%2e/file" })
        {
            using var response = await client.GetAsync(CreateUri(app, "/dav/" + path), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task AllWebDAVEndpointsBindPathsIncludingTheRoot()
    {
        await using var app = await StartApplicationAsync();
        using var client = new HttpClient();
        string[] methods = ["OPTIONS", "MKCOL", "GET", "PUT", "DELETE", "PROPFIND", "PROPPATCH", "HEAD", "COPY", "MOVE", "LOCK", "UNLOCK"];

        foreach (var method in methods)
        {
            foreach (var path in new[] { "", "/a//b/../file%20name", "/a%5Cfile" })
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), CreateUri(app, "/webdav" + path));
                if (method == "PROPPATCH")
                {
                    request.Content = new StringContent("<propertyupdate xmlns=\"DAV:\" />", System.Text.Encoding.UTF8, "application/xml");
                }

                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                var expected = path == "/a%5Cfile" ? HttpStatusCode.BadRequest : method switch
                {
                    "OPTIONS" => HttpStatusCode.OK,
                    "LOCK" => HttpStatusCode.NotImplemented,
                    "UNLOCK" => HttpStatusCode.BadRequest,
                    "GET" or "HEAD" => HttpStatusCode.NotFound,
                    "MKCOL" or "PUT" => path == "" ? HttpStatusCode.MethodNotAllowed : HttpStatusCode.Conflict,
                    "COPY" or "MOVE" => HttpStatusCode.BadRequest,
                    "DELETE" => path == "" ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound,
                    "PROPFIND" => HttpStatusCode.Forbidden,
                    "PROPPATCH" => path == "" ? HttpStatusCode.NotImplemented : HttpStatusCode.NotFound,
                    _ => throw new InvalidOperationException($"Unexpected method: {method}")
                };
                Assert.True(expected == response.StatusCode, $"{method} {path}: expected {expected}, got {response.StatusCode}");
            }
        }
    }

    private static Uri CreateUri(WebApplication app, string target) =>
        new(app.Urls.Single() + target, new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true });

    private static async Task<WebApplication> StartApplicationAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddWebDAVServer().AddFileProvider(_ => { }).AddClass2Support();
        var app = builder.Build();
        app.MapGroup("/dav").MapGet("{**resource}", (WebDAVPath? resource) => resource?.Value ?? string.Empty);
        app.MapWebDav("/webdav");
        await app.StartAsync();
        return app;
    }
}
