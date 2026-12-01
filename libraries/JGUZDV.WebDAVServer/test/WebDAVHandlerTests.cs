using System.Net;
using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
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
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropFind? request, CancellationToken cancellationToken) => HandleAsync(context, path, cancellationToken);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropertyUpdate request, CancellationToken cancellationToken) => HandleAsync(context, path, cancellationToken);
        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, LockInfo? request, CancellationToken cancellationToken) => HandleAsync(context, path, cancellationToken);

        public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
        {
            Assert.Equal(method, context.Request.Method);
            Assert.Equal(context.RequestAborted, cancellationToken);
            context.Response.Headers["X-Handler"] = method;
            context.Response.Headers["X-Path"] = path?.Value ?? "<root>";
            return Task.FromResult(Results.StatusCode(StatusCodes.Status202Accepted));
        }
    }
}
