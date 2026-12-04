using System.Net;
using System.Text;
using System.Xml.Linq;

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

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVXmlTests
{
    [Fact]
    public async Task EndpointsBindXmlAndWriteMultistatus()
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using (var result = await SendAsync(client, "PROPFIND", "<d:propfind xmlns:d=\"DAV:\" xmlns:c=\"urn:custom\"><d:prop><c:color/></d:prop></d:propfind>"))
        {
            Assert.Equal(HttpStatusCode.MultiStatus, result.StatusCode);
            Assert.Equal("application/xml", result.Content.Headers.ContentType!.MediaType);
            Assert.Equal("utf-8", result.Content.Headers.ContentType.CharSet);
            var xml = XDocument.Parse(await result.Content.ReadAsStringAsync());
            XNamespace dav = "DAV:";
            Assert.Equal(dav + "multistatus", xml.Root!.Name);
            Assert.Equal("/file", xml.Root.Element(dav + "response")!.Element(dav + "href")!.Value);
            Assert.Equal("HTTP/1.1 200 OK", xml.Root.Element(dav + "response")!.Element(dav + "status")!.Value);
        }
        var find = Assert.IsType<PropFind>(handler.LastRequest);
        var requested = Assert.IsType<Prop>(Assert.Single(find.Items!));
        Assert.Equal("color", Assert.Single(requested.Any!).LocalName);
        Assert.Equal("urn:custom", requested.Any[0].NamespaceURI);

        using (var result = await SendAsync(client, "PROPPATCH", "<propertyupdate xmlns=\"DAV:\" xmlns:c=\"urn:custom\"><set><prop><c:color>blue</c:color></prop></set><remove><prop><c:old/></prop></remove></propertyupdate>"))
        {
            Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        }

        var update = Assert.IsType<PropertyUpdate>(handler.LastRequest);
        Assert.Equal("blue", Assert.Single(Assert.IsType<PropSet>(update.Items![0]).Prop!.Any!).InnerText);
        Assert.Equal("old", Assert.Single(Assert.IsType<PropRemove>(update.Items[1]).Prop!.Any!).LocalName);

        using (var result = await SendAsync(client, "LOCK", "<lockinfo xmlns=\"DAV:\"><lockscope><exclusive/></lockscope><locktype><write/></locktype><owner><href>user</href></owner></lockinfo>"))
        {
            Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
        }

        var lockRequest = Assert.IsType<LockInfo>(handler.LastRequest);
        Assert.Equal(LockScopeChoice.Exclusive, lockRequest.LockScope!.ItemElementName);
        Assert.Equal("user", lockRequest.Owner!.InnerText);

        foreach (var method in new[] { "PROPFIND", "LOCK" })
        {
            using var result = await SendAsync(client, method, null);
            Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
            Assert.Null(handler.LastRequest);
        }
        using var missing = await SendAsync(client, "PROPPATCH", null);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Theory]
    [InlineData("<propfind xmlns=\"DAV:\">", "application/xml", HttpStatusCode.BadRequest)]
    [InlineData("<propfind xmlns=\"wrong\"/>", "application/xml", HttpStatusCode.BadRequest)]
    [InlineData("<propfind xmlns=\"DAV:\"/><extra/>", "application/xml", HttpStatusCode.BadRequest)]
    [InlineData("<!DOCTYPE propfind [<!ENTITY x 'test'>]><propfind xmlns=\"DAV:\">&x;</propfind>", "application/xml", HttpStatusCode.BadRequest)]
    [InlineData("<propfind xmlns=\"DAV:\"/>", "application/json", HttpStatusCode.UnsupportedMediaType)]
    [InlineData("<foo>", "application/json", HttpStatusCode.UnsupportedMediaType)]
    public async Task InvalidBodiesDoNotReachHandler(string xml, string mediaType, HttpStatusCode expected)
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var result = await SendAsync(client, "PROPFIND", xml, mediaType);
        Assert.Equal(expected, result.StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("<unclosed>")]
    [InlineData("<d:propfind xmlns:d=\"DAV:\"><d:prop><x:name xmlns:x=\"\"/></d:prop></d:propfind>")]
    public async Task MalformedPropFindWithXmlMediaTypeReturnsBadRequest(string xml)
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file");
        request.Headers.TryAddWithoutValidation("Depth", "0");
        request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(xml));
        request.Content.Headers.TryAddWithoutValidation("Content-Type", "application/xml");

        using var result = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("PROPFIND", "<propfind xmlns='DAV:'><propname/></propfind>", HttpStatusCode.MultiStatus)]
    [InlineData("PROPPATCH", "<propertyupdate xmlns='DAV:'><set><prop><note xmlns='urn:test'>value</note></prop></set></propertyupdate>", HttpStatusCode.Accepted)]
    [InlineData("LOCK", "<lockinfo xmlns='DAV:'><lockscope><exclusive/></lockscope><locktype><write/></locktype></lockinfo>", HttpStatusCode.Accepted)]
    public async Task XmlBodiesWithoutContentTypeBindForAllMethods(string method, string body, HttpStatusCode expected)
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var request = new HttpRequestMessage(new HttpMethod(method), "/dav/file");
        request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        using var result = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task LargeBodyIsRejectedBeforeHandler()
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var result = await SendAsync(client, "PROPFIND", new string('x', 1024 * 1024 + 1));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, result.StatusCode);
        Assert.Equal(0, handler.Calls);

        const string xml = "<propfind xmlns=\"DAV:\"><propname/></propfind>";
        using var atLimit = await SendAsync(client, "PROPFIND", xml + new string(' ', 1024 * 1024 - xml.Length));
        Assert.Equal(HttpStatusCode.MultiStatus, atLimit.StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task ChunkedBodyLimitAndUtf16XmlAreHandled()
    {
        var handler = new RecordingXmlHandler();
        await using var app = await StartAsync(handler);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using (var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file"))
        {
            request.Headers.TransferEncodingChunked = true;
            request.Content = new StringContent(new string('x', 1024 * 1024 + 1), Encoding.UTF8, "application/xml");
            using var result = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, result.StatusCode);
            Assert.Equal(0, handler.Calls);
        }

        using (var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file"))
        {
            request.Content = new StringContent("<?xml version=\"1.0\" encoding=\"utf-16\"?><propfind xmlns=\"DAV:\"><propname/></propfind>", Encoding.Unicode, "text/xml");
            using var result = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.MultiStatus, result.StatusCode);
            Assert.Equal(PropFindChoice.PropName, Assert.Single(Assert.IsType<PropFind>(handler.LastRequest).ItemsElementName!));
        }

        using (var request = new HttpRequestMessage(new HttpMethod("PROPPATCH"), "/dav/file"))
        {
            request.Content = new StringContent("<propertyupdate xmlns=\"DAV:\" xmlns:c=\"urn:custom\"><set><prop><c:title>caf\u00e9</c:title></prop></set></propertyupdate>", Encoding.Latin1, "application/xml");
            using var result = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Accepted, result.StatusCode);
            var update = Assert.IsType<PropertyUpdate>(handler.LastRequest);
            Assert.Equal("caf\u00e9", Assert.Single(Assert.IsType<PropSet>(Assert.Single(update.Items!)).Prop!.Any!).InnerText);
        }

        using (var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), "/dav/file"))
        {
            request.Content = new StringContent("<propfind xmlns=\"DAV:\"/>", Encoding.UTF8, "application/xml");
            request.Content.Headers.ContentType!.CharSet = "unknown-encoding";
            using var result = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, result.StatusCode);
        }
    }

    [Fact]
    public async Task XmlResultUsesDavNamespaceForPropRoot()
    {
        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;
        await WebDAVXml.Result(new Prop()).ExecuteAsync(context);
        body.Position = 0;
        var document = XDocument.Load(body);
        Assert.Equal(XName.Get("prop", "DAV:"), document.Root!.Name);
        Assert.Equal("application/xml; charset=utf-8", context.Response.ContentType);
    }

    [Fact]
    public async Task ErrorResultSerializesSuppliedConditionAndStatus()
    {
        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;
        var error = new Error
        {
            Items = [new ErrorLockTokenSubmitted { Hrefs = ["/locked"] }],
            ItemsElementName = [ErrorChoice.LockTokenSubmitted]
        };

        await WebDAVErrorResult.Create(error, StatusCodes.Status423Locked).ExecuteAsync(context);

        Assert.Equal(StatusCodes.Status423Locked, context.Response.StatusCode);
        Assert.Equal("application/xml; charset=utf-8", context.Response.ContentType);
        Assert.Equal(body.Length, context.Response.ContentLength);
        body.Position = 0;
        var document = XDocument.Load(body);
        XNamespace dav = "DAV:";
        Assert.Equal(dav + "error", document.Root!.Name);
        Assert.Equal("/locked", document.Root.Element(dav + "lock-token-submitted")!.Element(dav + "href")!.Value);
    }

    [Theory]
    [InlineData("propfind", "<propfind xmlns=\"DAV:\"><propname/></propfind>")]
    [InlineData("propertyupdate", "<propertyupdate xmlns=\"DAV:\"><set><prop/></set></propertyupdate>")]
    [InlineData("lockinfo", "<lockinfo xmlns=\"DAV:\"><lockscope><exclusive/></lockscope><locktype><write/></locktype></lockinfo>")]
    public async Task ModelsBindInCustomMinimalEndpoints(string name, string xml)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        await using var app = builder.Build();
        app.MapPost("/optional/propfind", (PropFind? value) => value is null ? "empty" : value.ItemsElementName![0].ToString());
        app.MapPost("/required/propfind", (PropFind value) => value.ItemsElementName![0].ToString());
        app.MapPost("/optional/propertyupdate", (PropertyUpdate? value) => value is null ? "empty" : value.Items![0].GetType().Name);
        app.MapPost("/required/propertyupdate", (PropertyUpdate value) => value.Items![0].GetType().Name);
        app.MapPost("/optional/lockinfo", (LockInfo? value) => value is null ? "empty" : value.LockScope!.ItemElementName.ToString());
        app.MapPost("/required/lockinfo", (LockInfo value) => value.LockScope!.ItemElementName.ToString());
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var expected = name switch { "propfind" => "PropName", "propertyupdate" => "PropSet", _ => "Exclusive" };
        foreach (var kind in new[] { "optional", "required" })
        {
            using var valid = await client.PostAsync($"/{kind}/{name}", new StringContent(xml, Encoding.UTF8, "application/xml"));
            Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
            Assert.Equal(expected, await valid.Content.ReadAsStringAsync());
            using var empty = await client.PostAsync($"/{kind}/{name}", null);
            Assert.Equal(kind == "optional" ? HttpStatusCode.OK : HttpStatusCode.BadRequest, empty.StatusCode);
            if (kind == "optional")
            {
                Assert.Equal("empty", await empty.Content.ReadAsStringAsync());
            }

            using var malformed = await client.PostAsync($"/{kind}/{name}", new StringContent("<broken", Encoding.UTF8, "application/xml"));
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using var wrongMediaType = await client.PostAsync($"/{kind}/{name}", new StringContent(xml, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongMediaType.StatusCode);
        }
    }

    [Fact]
    public async Task BindingUsesRequestCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("<propfind xmlns=\"DAV:\"/>"));
        context.Request.ContentType = "application/xml";
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await PropFind.BindAsync(context));
    }

    private static async Task<WebApplication> StartAsync(RecordingXmlHandler handler)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<IPropFindHandler>(handler);
        builder.Services.AddSingleton<IPropPatchHandler>(handler);
        builder.Services.AddSingleton<ILockHandler>(handler);
        builder.Services.AddWebDAVServer().AddClass2Support();
        var app = builder.Build();
        app.MapWebDav("/dav");
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string? xml, string mediaType = "application/xml")
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/dav/file");
        if (xml is not null)
        {
            request.Content = new StringContent(xml, Encoding.UTF8, mediaType);
        }

        return await client.SendAsync(request);
    }

    private sealed class RecordingXmlHandler : IPropFindHandler, IPropPatchHandler, ILockHandler
    {
        public object? LastRequest { get; private set; }
        public int Calls { get; private set; }

        public Task<IResult> HandleAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken cancellationToken)
        {
            LastRequest = request;
            Calls++;
            if (request is null)
            {
                return Task.FromResult(Results.Accepted());
            }

            return Task.FromResult(WebDAVXml.Result(new MultiStatus
            {
                Responses = [new Response { Href = "/file", Items = ["HTTP/1.1 200 OK"], ItemsElementName = [ResponseChoice.Status] }]
            }, StatusCodes.Status207MultiStatus));
        }

        public Task<IResult> HandleAsync(WebDAVPath path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken cancellationToken)
        {
            LastRequest = request;
            Calls++;
            return Task.FromResult(Results.Accepted());
        }

        public Task<IResult> HandleAsync(WebDAVPath path, LockInfo? request, LockHeaders headers, CancellationToken cancellationToken)
        {
            LastRequest = request;
            Calls++;
            return Task.FromResult(Results.Accepted());
        }
    }
}
