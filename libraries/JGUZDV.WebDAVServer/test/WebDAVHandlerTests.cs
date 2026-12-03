using System.Net;

using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVHandlerTests
{
    private static readonly (string Method, Type Service, Type Implementation)[] Handlers =
    [
        ("OPTIONS", typeof(IOptionsHandler), typeof(OptionsHandler)),
        ("MKCOL", typeof(IMkColHandler), typeof(MkColHandler)),
        ("GET", typeof(IGetHandler), typeof(GetHandler)),
        ("PUT", typeof(IPutHandler), typeof(PutHandler)),
        ("DELETE", typeof(IDeleteHandler), typeof(DeleteHandler)),
        ("PROPFIND", typeof(IPropFindHandler), typeof(PropFindHandler)),
        ("PROPPATCH", typeof(IPropPatchHandler), typeof(PropPatchHandler)),
        ("HEAD", typeof(IHeadHandler), typeof(GetHandler)),
        ("COPY", typeof(ICopyHandler), typeof(CopyHandler)),
        ("MOVE", typeof(IMoveHandler), typeof(MoveHandler)),
        ("LOCK", typeof(ILockHandler), typeof(LockHandler)),
        ("UNLOCK", typeof(IUnlockHandler), typeof(UnlockHandler))
    ];

    [Fact]
    public void RegistersAllHandlersOnceWithScopedLifetimes()
    {
        var services = new ServiceCollection();
        WebDAVServerBuilder builder = services.AddWebDAVServer().AddFileProvider(_ => { });
        Assert.Same(services, builder.Services);
        services.AddWebDAVServer();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        foreach (var (_, service, implementation) in Handlers.Where(handler => handler.Method is not ("LOCK" or "UNLOCK")))
        {
            var descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == service);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.Equal(implementation, descriptor.ImplementationType);

            var first = firstScope.ServiceProvider.GetRequiredService(service);
            Assert.Equal(implementation, first.GetType());
            Assert.Same(first, firstScope.ServiceProvider.GetRequiredService(service));
            Assert.NotSame(first, secondScope.ServiceProvider.GetRequiredService(service));
        }

        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TransferHandler)).Lifetime);
        var transfer = firstScope.ServiceProvider.GetRequiredService<TransferHandler>();
        Assert.Same(transfer, firstScope.ServiceProvider.GetRequiredService<TransferHandler>());
        Assert.NotSame(transfer, secondScope.ServiceProvider.GetRequiredService<TransferHandler>());
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(ILockHandler));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IUnlockHandler));
    }

    [Fact]
    public void AddClass2SupportRegistersDefaultLockHandlersAndEnablesOptions()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer().AddFileProvider(_ => { });
        Assert.Same(builder, builder.AddClass2Support());

        Assert.Equal(typeof(LockHandler), Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILockHandler)).ImplementationType);
        Assert.Equal(typeof(UnlockHandler), Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IUnlockHandler)).ImplementationType);

        using var provider = services.BuildServiceProvider();
        Assert.True(provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<WebDAVServerOptions>>().Value.SupportsClass2);
    }

    [Fact]
    public void AddClass2SupportRegistersProvidedLockHandlers()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer().AddFileProvider(_ => { });
        Assert.Same(builder, builder.AddClass2Support<CustomLockHandler, CustomUnlockHandler>());

        Assert.Equal(typeof(CustomLockHandler), Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILockHandler)).ImplementationType);
        Assert.Equal(typeof(CustomUnlockHandler), Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IUnlockHandler)).ImplementationType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EndpointsDispatchToTheirSpecificCustomHandlers(bool registerCustomHandlersFirst)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        if (!registerCustomHandlersFirst)
        {
            builder.Services.AddWebDAVServer();
        }

        foreach (var (method, service, _) in Handlers)
        {
            builder.Services.AddScoped(service, _ => new RecordingHandler(method));
        }

        if (registerCustomHandlersFirst)
        {
            builder.Services.AddWebDAVServer();
        }

        await using var app = builder.Build();
        app.MapWebDav("/class1");
        app.MapWebDav("/class2");
        app.MapWebDav("/locking");
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient();

        foreach (var (method, _, _) in Handlers)
        {
            foreach (var prefix in new[] { "/class1", "/class2", "/locking" })
            {
                foreach (var path in new[] { "", "/", "/a//b/../file%20name", "/a%5Cfile" })
                {
                    var uri = new Uri(app.Urls.Single() + prefix + path,
                        new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true });
                    using var request = new HttpRequestMessage(new HttpMethod(method), uri);
                    request.Headers.TryAddWithoutValidation("If", "(<opaquelocktoken:example>)");
                    request.Headers.TryAddWithoutValidation("If-Match", "\"etag\"");
                    request.Headers.TryAddWithoutValidation("Depth", "1");
                    request.Headers.TryAddWithoutValidation("Destination", "http://example.test/destination");
                    request.Headers.TryAddWithoutValidation("Overwrite", "F");
                    request.Headers.TryAddWithoutValidation("Timeout", "Second-30, Infinite");
                    request.Headers.TryAddWithoutValidation("Lock-Token", "<opaquelocktoken:example>");
                    request.Headers.TryAddWithoutValidation("Range", "bytes=0-4");
                    request.Headers.TryAddWithoutValidation("If-Range", "\"etag\"");
                    if (method == "PROPPATCH")
                    {
                        request.Content = new StringContent("<propertyupdate xmlns=\"DAV:\" />", System.Text.Encoding.UTF8, "application/xml");
                    }

                    using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                    var expectedStatus = path == "/a%5Cfile" ? HttpStatusCode.BadRequest : HttpStatusCode.Accepted;
                    Assert.Equal(expectedStatus, response.StatusCode);
                    if (expectedStatus == HttpStatusCode.Accepted)
                    {
                        Assert.Equal(method, Assert.Single(response.Headers.GetValues("X-Handler")));
                        Assert.Equal(path is "" or "/" ? "<root>" : "a/file name", Assert.Single(response.Headers.GetValues("X-Path")));
                    }
                    else
                    {
                        Assert.False(response.Headers.Contains("X-Handler"));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptionsAdvertisesCapabilitiesFromConfiguredOptions(bool enableClass2Support)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var options = builder.Services.AddWebDAVServer();
        if (enableClass2Support)
        {
            options.AddClass2Support();
        }
        await using var app = builder.Build();
        app.MapWebDav("/class1");
        app.MapWebDav("/class2");
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        var expectedDav = enableClass2Support ? "1, 2" : "1";
        var expectedAllow = enableClass2Support
            ? "OPTIONS, MKCOL, GET, PUT, DELETE, PROPFIND, PROPPATCH, HEAD, COPY, MOVE, LOCK, UNLOCK"
            : "OPTIONS, MKCOL, GET, PUT, DELETE, PROPFIND, PROPPATCH, HEAD, COPY, MOVE";
        foreach (var path in new[] { "/class1", "/class2" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, path);
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expectedDav, Assert.Single(response.Headers.GetValues("DAV")));
            Assert.Equal(expectedAllow, Assert.Single(response.Content.Headers.NonValidated["Allow"]));
        }
    }

    public sealed class CustomLockHandler : ILockHandler
    {
        public Task<IResult> HandleAsync(WebDAVPath path, LockInfo? request, LockHeaders headers, CancellationToken cancellationToken)
            => Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }

    public sealed class CustomUnlockHandler : IUnlockHandler
    {
        public Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken)
            => Task.FromResult(Results.StatusCode(StatusCodes.Status501NotImplemented));
    }

    private sealed class RecordingHandler(string method) :
        IOptionsHandler, IMkColHandler, IGetHandler, IPutHandler, IDeleteHandler,
        IPropFindHandler, IPropPatchHandler, IHeadHandler, ICopyHandler, IMoveHandler,
        ILockHandler, IUnlockHandler
    {
        public Task<IResult> HandleAsync(WebDAVPath path, OptionsHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, Stream body, MkColHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, GetHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, Stream body, PutHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, Stream body, DeleteHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, HeadHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, Stream body, CopyHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, Stream body, MoveHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, LockInfo? request, LockHeaders headers, CancellationToken token) => Record(path, headers, token);
        public Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken token) => Record(path, headers, token);

        private Task<IResult> Record(WebDAVPath path, ConditionalRequestHeaders headers, CancellationToken cancellationToken)
        {
            var condition = Assert.Single(Assert.Single(Assert.IsType<IfHeader>(headers.If).Lists).Conditions);
            Assert.Equal(new Uri("opaquelocktoken:example"), condition.StateToken);
            Assert.Equal("\"etag\"", headers.IfMatch.ToString());
            if (headers is ReadHeaders read)
            {
                Assert.Equal("bytes=0-4", read.Range.ToString());
                Assert.Equal("\"etag\"", read.IfRange.ToString());
            }
            if (headers is PropFindHeaders find)
            {
                Assert.Equal(DepthHeader.One, find.Depth);
            }
            if (headers is DeleteHeaders delete)
            {
                Assert.Equal(DepthHeader.One, delete.Depth);
            }

            if (headers is CopyMoveHeaders copyMove)
            {
                Assert.Equal("http://example.test/destination", copyMove.Destination.ToString());
                Assert.False(copyMove.Overwrite);
                Assert.Equal(DepthHeader.One, copyMove.Depth);
            }
            if (headers is LockHeaders lockHeaders)
            {
                Assert.Equal(DepthHeader.One, lockHeaders.Depth);
                var preferences = Assert.IsType<TimeoutHeader>(lockHeaders.Timeout).Values;
                Assert.Equal(TimeSpan.FromSeconds(30), preferences[0].Duration);
                Assert.True(preferences[1].IsInfinite);
            }
            if (headers is UnlockHeaders unlock)
            {
                Assert.Equal(new Uri("opaquelocktoken:example"), unlock.LockToken);
            }

            return Task.FromResult<IResult>(new RecordingResult(method, path, cancellationToken));
        }
    }

    private sealed class RecordingResult(string method, WebDAVPath path, CancellationToken cancellationToken) : IResult
    {
        public Task ExecuteAsync(HttpContext context)
        {
            Assert.Equal(method, context.Request.Method);
            Assert.Equal(context.RequestAborted, cancellationToken);
            context.Response.Headers["X-Handler"] = method;
            context.Response.Headers["X-Path"] = path == default ? "<root>" : path.Value;
            context.Response.StatusCode = StatusCodes.Status202Accepted;
            return Task.CompletedTask;
        }
    }
}
