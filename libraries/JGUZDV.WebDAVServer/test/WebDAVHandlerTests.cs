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
        services.AddFileProviders();
        Assert.Same(services, services.AddWebDAVServer());
        services.AddWebDAVServer();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        foreach (var (_, service, implementation) in Handlers)
        {
            var descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == service);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.Equal(implementation, descriptor.ImplementationType);

            var first = firstScope.ServiceProvider.GetRequiredService(service);
            Assert.Equal(implementation, first.GetType());
            Assert.Same(first, firstScope.ServiceProvider.GetRequiredService(service));
            Assert.NotSame(first, secondScope.ServiceProvider.GetRequiredService(service));
        }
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
            builder.Services.AddWebDAVServer();

        foreach (var (method, service, _) in Handlers)
            builder.Services.AddScoped(service, _ => new RecordingHandler(method));

        if (registerCustomHandlersFirst)
            builder.Services.AddWebDAVServer();

        await using var app = builder.Build();
        app.MapClass1Endpoints("/class1");
        app.MapClass1Endpoints("/class2");
        app.MapClass2Endpoints("/class2");
        app.MapClass2Endpoints("/locking");
        await app.StartAsync();
        using var client = new HttpClient();

        foreach (var (method, _, _) in Handlers)
        {
            var isLocking = method is "LOCK" or "UNLOCK";
            foreach (var prefix in new[] { "/class1", "/class2", "/locking" })
            {
                var isMapped = prefix == "/class2" || (prefix == "/locking" ? isLocking : !isLocking);
                foreach (var path in new[] { "", "/a//b/../file%20name", "/a%5Cfile" })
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
                        request.Content = new StringContent("<propertyupdate xmlns=\"DAV:\" />", System.Text.Encoding.UTF8, "application/xml");
                    using var response = await client.SendAsync(request);
                    var expectedStatus = !isMapped ? HttpStatusCode.MethodNotAllowed
                        : path == "/a%5Cfile" ? HttpStatusCode.BadRequest
                        : HttpStatusCode.Accepted;
                    Assert.Equal(expectedStatus, response.StatusCode);
                    if (expectedStatus == HttpStatusCode.Accepted)
                    {
                        Assert.Equal(method, Assert.Single(response.Headers.GetValues("X-Handler")));
                        Assert.Equal(path == "" ? "<root>" : "a/file name", Assert.Single(response.Headers.GetValues("X-Path")));
                    }
                    else
                    {
                        Assert.False(response.Headers.Contains("X-Handler"));
                    }
                }
            }
        }
    }

    private sealed class RecordingHandler(string method) :
        IOptionsHandler, IMkColHandler, IGetHandler, IPutHandler, IDeleteHandler,
        IPropFindHandler, IPropPatchHandler, IHeadHandler, ICopyHandler, IMoveHandler,
        ILockHandler, IUnlockHandler
    {
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, OptionsHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, MkColHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, GetHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PutHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, DeleteHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropFind? request, PropFindHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, HeadHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CopyHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, MoveHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, LockInfo? request, LockHeaders headers, CancellationToken token) => Record(context, path, headers, token);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, UnlockHeaders headers, CancellationToken token) => Record(context, path, headers, token);

        private Task<IResult> Record(HttpContext context, WebDAVPath? path, ConditionalRequestHeaders headers, CancellationToken cancellationToken)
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
                Assert.Equal(DepthHeader.One, find.Depth);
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
                Assert.Equal(new Uri("opaquelocktoken:example"), unlock.LockToken);
            Assert.Equal(method, context.Request.Method);
            Assert.Equal(context.RequestAborted, cancellationToken);
            context.Response.Headers["X-Handler"] = method;
            context.Response.Headers["X-Path"] = path?.Value ?? "<root>";
            return Task.FromResult(Results.StatusCode(StatusCodes.Status202Accepted));
        }
    }
}
