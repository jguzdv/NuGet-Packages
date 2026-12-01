using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Endpoints
{
    public static class Class2Endpoints
    {
        extension(IEndpointRouteBuilder builder)
        {
            /// <summary>
            /// Adds the WebDAV class2 endpoints
            /// </summary>
            public IEndpointRouteBuilder MapClass2Endpoints(string prefix)
            {
                var class2 = builder.MapGroup(prefix)
                    .ExcludeFromDescription();

                class2.MapMethods("{**path}", ["LOCK"], LockAsync);
                class2.MapMethods("{**path}", ["UNLOCK"], UnlockAsync);

                return builder;
            }

            private static Task<IResult> LockAsync(HttpContext context, WebDAVPath? path, LockInfo? body, LockHeaders headers, ILockHandler handler, CancellationToken cancellationToken)
                => handler.HandleAsync(context, path, body, headers, cancellationToken);

            private static Task<IResult> UnlockAsync(HttpContext context, WebDAVPath? path, UnlockHeaders headers, IUnlockHandler handler, CancellationToken cancellationToken)
                => handler.HandleAsync(context, path, headers, cancellationToken);
        }
    }
}
