using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Endpoints;

/// <summary>Maps the configured WebDAV endpoint set.</summary>
public static class WebDAVEndpoints
{
    extension(IEndpointRouteBuilder builder)
    {
        /// <summary>Maps WebDAV class 1 and class 2 methods under the specified prefix.</summary>
        public IEndpointRouteBuilder MapWebDav(string prefix)
        {
            var endpoints = builder.MapGroup(prefix)
                .ExcludeFromDescription();
            endpoints.AddEndpointFilter(async (context, next) =>
            {
                var path = context.Arguments.OfType<WebDAVPath>().FirstOrDefault();
                if (PropertySidecar.IsReserved(path.Value))
                {
                    return Results.NotFound();
                }

                var destination = context.Arguments.OfType<CopyMoveHeaders>().FirstOrDefault()?.DestinationPath;
                if (destination is { } target && PropertySidecar.IsReserved(target.Value))
                {
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                return await next(context);
            });

            MapClass1(endpoints);
            MapClass2(endpoints);

            return builder;
        }
    }

    private static void MapClass1(RouteGroupBuilder endpoints)
    {
        endpoints.MapMethods("{**path=/}", ["OPTIONS"], OptionsAsync);
        endpoints.MapMethods("{**path=/}", ["MKCOL"], MkColAsync);
        endpoints.MapMethods("{**path=/}", ["GET"], GetAsync);
        endpoints.MapMethods("{**path=/}", ["PUT"], PutAsync);
        endpoints.MapMethods("{**path=/}", ["DELETE"], DeleteAsync);
        endpoints.MapMethods("{**path=/}", ["PROPFIND"], PropFindAsync);
        endpoints.MapMethods("{**path=/}", ["PROPPATCH"], PropPatchAsync);
        endpoints.MapMethods("{**path=/}", ["HEAD"], HeadAsync);
        endpoints.MapMethods("{**path=/}", ["COPY"], CopyAsync);
        endpoints.MapMethods("{**path=/}", ["MOVE"], MoveAsync);
    }

    private static void MapClass2(RouteGroupBuilder endpoints)
    {
        endpoints.MapMethods("{**path=/}", ["LOCK"], LockAsync);
        endpoints.MapMethods("{**path=/}", ["UNLOCK"], UnlockAsync);
    }

    private static Task<IResult> OptionsAsync(WebDAVPath path, OptionsHeaders headers, IOptionsHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, headers, cancellationToken);

    private static Task<IResult> MkColAsync(HttpContext context, WebDAVPath path, MkColHeaders headers, IMkColHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, context.Request.Body, headers, cancellationToken);

    private static Task<IResult> GetAsync(WebDAVPath path, GetHeaders headers, IGetHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, headers, cancellationToken);

    private static Task<IResult> PutAsync(HttpContext context, WebDAVPath path, PutHeaders headers, IPutHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, context.Request.Body, headers, cancellationToken);

    private static Task<IResult> DeleteAsync(HttpContext context, WebDAVPath path, DeleteHeaders headers, IDeleteHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, context.Request.Body, headers, cancellationToken);

    private static Task<IResult> PropFindAsync(WebDAVPath path, PropFind? body, PropFindHeaders headers, IPropFindHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, body, headers, cancellationToken);

    private static Task<IResult> PropPatchAsync(WebDAVPath path, PropertyUpdate body, PropPatchHeaders headers, IPropPatchHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, body, headers, cancellationToken);

    private static Task<IResult> HeadAsync(WebDAVPath path, HeadHeaders headers, IHeadHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, headers, cancellationToken);

    private static Task<IResult> CopyAsync(HttpContext context, WebDAVPath path, CopyHeaders headers, ICopyHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, context.Request.Body, headers, cancellationToken);

    private static Task<IResult> MoveAsync(HttpContext context, WebDAVPath path, MoveHeaders headers, IMoveHandler handler, CancellationToken cancellationToken)
        => handler.HandleAsync(path, context.Request.Body, headers, cancellationToken);

    private static Task<IResult> LockAsync(HttpContext context, WebDAVPath path, LockInfo? body, LockHeaders headers, CancellationToken cancellationToken)
        => context.RequestServices.GetService<ILockHandler>()?.HandleAsync(path, body, headers, cancellationToken)
            ?? Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));

    private static Task<IResult> UnlockAsync(HttpContext context, WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken)
        => context.RequestServices.GetService<IUnlockHandler>()?.HandleAsync(path, headers, cancellationToken)
            ?? Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));
}
