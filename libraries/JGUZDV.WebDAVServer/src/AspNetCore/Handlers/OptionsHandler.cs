using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Builds WebDAV OPTIONS responses.</summary>
public sealed class OptionsHandler(IOptions<WebDAVServerOptions> options) : IOptionsHandler
{
    private const string Class1Methods = "OPTIONS, MKCOL, GET, PUT, DELETE, PROPFIND, PROPPATCH, HEAD, COPY, MOVE";
    private const string Class2Methods = Class1Methods + ", LOCK, UNLOCK";

    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, OptionsHeaders headers, CancellationToken cancellationToken)
        => Task.FromResult<IResult>(options.Value.SupportsClass2
            ? new OptionsResult(Class2Methods, "1, 2")
            : new OptionsResult(Class1Methods, "1"));

    private sealed class OptionsResult(string allowedMethods, string davClasses) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = StatusCodes.Status200OK;
            httpContext.Response.Headers["Allow"] = allowedMethods;
            httpContext.Response.Headers["DAV"] = davClasses;
            return Task.CompletedTask;
        }
    }
}
