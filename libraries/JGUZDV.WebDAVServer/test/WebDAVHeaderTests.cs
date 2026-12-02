using System.Net;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVHeaderTests
{
    [Fact]
    public void IfParsesTaggedAlternativesAndNegatedConditions()
    {
        Assert.True(IfHeader.TryParse("<https://example.test/a> (<opaquelocktoken:one> Not [W/\"abc\"]) ([\"def\"]) <https://example.test/b> (Not <opaquelocktoken:two>)", out var header));
        Assert.NotNull(header);
        Assert.Equal(3, header.Lists.Count);
        Assert.Equal(new Uri("https://example.test/a"), header.Lists[0].ResourceTag);
        Assert.Equal(new Uri("https://example.test/a"), header.Lists[1].ResourceTag);
        Assert.Equal(new Uri("https://example.test/b"), header.Lists[2].ResourceTag);
        Assert.Equal(new Uri("opaquelocktoken:one"), header.Lists[0].Conditions[0].StateToken);
        Assert.True(header.Lists[0].Conditions[1].Not);
        Assert.True(header.Lists[0].Conditions[1].ETag!.IsWeak);
        Assert.Equal("\"abc\"", header.Lists[0].Conditions[1].ETag!.Tag);
        Assert.Equal("\"def\"", Assert.Single(header.Lists[1].Conditions).ETag!.Tag);
        Assert.True(Assert.Single(header.Lists[2].Conditions).Not);
        Assert.True(IfHeader.TryParse("([\"a]b\"])", out var bracket));
        Assert.Equal("\"a]b\"", Assert.Single(Assert.Single(bracket!.Lists).Conditions).ETag!.Tag);
        Assert.True(IfHeader.TryParse("(not <opaquelocktoken:one>)", out var lowercase));
        Assert.True(Assert.Single(Assert.Single(lowercase!.Lists).Conditions).Not);
    }

    [Theory]
    [InlineData("")]
    [InlineData("()")]
    [InlineData("(<relative>)")]
    [InlineData("(<opaquelocktoken:a b>)")]
    [InlineData("<> (<opaquelocktoken:x>)")]
    [InlineData("([*])")]
    [InlineData("(Not<opaquelocktoken:x>)")]
    [InlineData("(<opaquelocktoken:x>) garbage")]
    [InlineData("(<opaquelocktoken:x>) <https://example.test/a> (<opaquelocktoken:y>)")]
    [InlineData("<https://example.test/a>")]
    public void IfRejectsMalformedConditions(string value)
    {
        Assert.False(IfHeader.TryParse(value, out var header));
        Assert.Null(header);
    }

    [Fact]
    public void TimeoutPreservesOrderedPreferencesAndExtensions()
    {
        Assert.True(TimeoutHeader.TryParse(new StringValues(new[] { "Second-30, Infinite", "Other-5" }), out var header));
        Assert.NotNull(header);
        Assert.Equal(TimeSpan.FromSeconds(30), header.Values[0].Duration);
        Assert.True(header.Values[1].IsInfinite);
        Assert.Equal("Other-5", header.Values[2].RawValue);
        Assert.Null(header.Values[2].Duration);
        Assert.False(TimeoutHeader.TryParse("Second--1", out _));
        Assert.False(TimeoutHeader.TryParse("Second-4294967296", out _));
        Assert.False(TimeoutHeader.TryParse("Infinite,", out _));
    }

    [Fact]
    public async Task MinimalApiBindsHeadersAndRejectsInvalidValuesBeforeHandlers()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var handler = new FindHandler();
        builder.Services.AddSingleton<IPropFindHandler>(handler);
        builder.Services.AddWebDAVServer();
        await using var app = builder.Build();
        app.MapClass1Endpoints("/dav");
        app.MapGet("/custom", (PropFindHeaders headers) => headers.Depth.ToString());
        app.MapGet("/copy", (CopyHeaders headers) => headers.Overwrite?.ToString() ?? "missing");
        app.MapGet("/lock", (LockHeaders headers) => headers.Timeout?.Values.Count.ToString() ?? "missing");
        app.MapGet("/unlock", (UnlockHeaders headers) => headers.LockToken?.ToString() ?? "missing");
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var custom = new HttpRequestMessage(HttpMethod.Get, "/custom");
        custom.Headers.TryAddWithoutValidation("Depth", "0");
        using var customResponse = await client.SendAsync(custom, TestContext.Current.CancellationToken);
        Assert.Equal("Zero", await customResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        using var valid = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file");
        using var validResponse = await client.SendAsync(valid, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, validResponse.StatusCode);
        Assert.Equal(DepthHeader.Infinity, handler.LastDepth);
        Assert.Equal(1, handler.Calls);

        foreach (var (name, value) in new[] { ("Depth", "2"), ("Depth", "0,1"), ("If", "()") })
        {
            using var invalid = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file");
            invalid.Headers.TryAddWithoutValidation(name, value);
            using var response = await client.SendAsync(invalid, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(1, handler.Calls);
        }

        foreach (var (path, name, value) in new[]
        {
            ("/copy", "Overwrite", "yes"), ("/copy", "Depth", "2"),
            ("/lock", "Timeout", "Second--1"), ("/lock", "Depth", "2"),
            ("/unlock", "Lock-Token", "not-bracketed")
        })
        {
            using var invalid = new HttpRequestMessage(HttpMethod.Get, path);
            invalid.Headers.TryAddWithoutValidation(name, value);
            using var response = await client.SendAsync(invalid, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        foreach (var path in new[] { "/copy", "/lock", "/unlock" })
        {
            using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal("missing", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
    }

    private sealed class FindHandler : IPropFindHandler
    {
        public int Calls { get; private set; }
        public DepthHeader LastDepth { get; private set; }

        public Task<IResult> HandleAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken cancellationToken)
        {
            Calls++;
            LastDepth = headers.Depth;
            return Task.FromResult(Results.Accepted());
        }
    }
}
