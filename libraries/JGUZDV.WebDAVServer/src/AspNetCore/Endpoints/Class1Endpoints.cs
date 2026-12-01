using Microsoft.AspNetCore.Http.HttpResults;

namespace JGUZDV.WebDAVServer.AspNetCore.Endpoints
{
    public static class EndpointExtensions
    {
        extension(IEndpointRouteBuilder builder)
        {
            public IEndpointRouteBuilder AddWebDAVServer(string prefix, WebDAVClasses classes)
            {
                if (classes >= WebDAVClasses.Class1)
                {
                    builder.AddClass1Endpoints(prefix);
                }
                if (classes >= WebDAVClasses.Class2)
                {
                    builder.AddClass2Endpoints(prefix);
                }

                return builder;
            }
        }
    }

    public static class Class1Endpoints
    {
        extension(IEndpointRouteBuilder builder)
        {
            /// <summary>
            /// Adds WebDAV class 1 endpoints
            /// </summary>
            public IEndpointRouteBuilder AddClass1Endpoints(string prefix)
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

            private static Task<IResult> QueryOptionsAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> MkColAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> GetAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> PutAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> DeleteAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> PropFindAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> PropPatchAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> HeadAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> CopyAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> MoveAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }
        }
    }

    public static class Class2Endpoints
    {
        extension(IEndpointRouteBuilder builder)
        {
            /// <summary>
            /// Adds the WebDAV class2 endpoints
            /// </summary>
            public IEndpointRouteBuilder AddClass2Endpoints(string prefix)
            {
                var class2 = builder.MapGroup(prefix)
                    .ExcludeFromDescription();

                class2.MapMethods("{**path}", ["LOCK"], LockAsync);
                class2.MapMethods("{**path}", ["UNLOCK"], UnlockAsync);

                return builder;
            }

            private static Task<IResult> LockAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }

            private static Task<IResult> UnlockAsync(HttpContext context, WebDAVPath? path, CancellationToken cancellationToken)
            {
                return Task.FromResult(Results.Ok());
            }
        }
    }

    /// <summary>
    /// Decides which WebDAV classes are supported by the server
    /// </summary>
    public enum WebDAVClasses
    {
        /// <summary>
        /// Basic file operations
        /// </summary>
        Class1,

        /// <summary>
        /// Enables locking
        /// </summary>
        Class2
    }
}
