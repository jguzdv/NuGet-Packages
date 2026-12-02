using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Endpoints;

/// <summary>Maps WebDAV class 1 methods, which do not require locking.</summary>
public static class Class1Endpoints
{
    extension(IEndpointRouteBuilder builder)
    {
        /// <summary>
        /// Adds WebDAV class 1 endpoints
        /// </summary>
        public IEndpointRouteBuilder MapClass1Endpoints(string prefix)
        {
            var class1 = builder.MapGroup(prefix)
                .ExcludeFromDescription();

            class1.MapMethods("{**path=/}", ["OPTIONS"], QueryOptionsAsync);
            class1.MapMethods("{**path=/}", ["MKCOL"], MkColAsync);
            class1.MapMethods("{**path=/}", ["GET"], GetAsync);
            class1.MapMethods("{**path=/}", ["PUT"], PutAsync);
            class1.MapMethods("{**path=/}", ["DELETE"], DeleteAsync);
            class1.MapMethods("{**path=/}", ["PROPFIND"], PropFindAsync);
            class1.MapMethods("{**path=/}", ["PROPPATCH"], PropPatchAsync);
            class1.MapMethods("{**path=/}", ["HEAD"], HeadAsync);
            class1.MapMethods("{**path=/}", ["COPY"], CopyAsync);
            class1.MapMethods("{**path=/}", ["MOVE"], MoveAsync);

            return builder;
        }

        private static Task<IResult> QueryOptionsAsync(WebDAVPath path, OptionsHeaders headers, IOptionsHandler handler, CancellationToken cancellationToken)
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
    }
}
