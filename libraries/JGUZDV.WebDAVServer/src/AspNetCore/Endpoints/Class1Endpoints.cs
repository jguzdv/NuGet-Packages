using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore.Endpoints;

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

            class1.MapMethods("{**path}", ["OPTIONS"], QueryOptionsAsync);
            class1.MapMethods("{**path}", ["MKCOL"], MkColAsync);
            class1.MapMethods("{**path}", ["GET"], GetAsync);
            class1.MapMethods("{**path}", ["PUT"], PutAsync);
            class1.MapMethods("{**path}", ["DELETE"], DeleteAsync);
            class1.MapMethods("{**path}", ["PROPFIND"], PropFindAsync);
            class1.MapMethods("{**path}", ["PROPPATCH"], PropPatchAsync);
            class1.MapMethods("{**path}", ["HEAD"], HeadAsync);
            class1.MapMethods("{**path}", ["COPY"], CopyAsync);
            class1.MapMethods("{**path}", ["MOVE"], MoveAsync);

            return builder;
        }

        private static Task<IResult> QueryOptionsAsync(HttpContext context, WebDAVPath? path, IOptionsHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> MkColAsync(HttpContext context, WebDAVPath? path, IMkColHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> GetAsync(HttpContext context, WebDAVPath? path, IGetHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> PutAsync(HttpContext context, WebDAVPath? path, IPutHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> DeleteAsync(HttpContext context, WebDAVPath? path, IDeleteHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> PropFindAsync(HttpContext context, WebDAVPath? path, PropFind? body, IPropFindHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, body, cancellationToken);

        private static Task<IResult> PropPatchAsync(HttpContext context, WebDAVPath? path, PropertyUpdate body, IPropPatchHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, body, cancellationToken);

        private static Task<IResult> HeadAsync(HttpContext context, WebDAVPath? path, IHeadHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> CopyAsync(HttpContext context, WebDAVPath? path, ICopyHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);

        private static Task<IResult> MoveAsync(HttpContext context, WebDAVPath? path, IMoveHandler handler, CancellationToken cancellationToken)
            => handler.HandleAsync(context, path, cancellationToken);
    }
}