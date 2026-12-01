using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Registers WebDAV request handlers with dependency injection.</summary>
public static class WebDAVServiceCollectionExtensions
{
    /// <summary>Registers replaceable, scoped handlers for all Class 1 and Class 2 methods.</summary>
    public static IServiceCollection AddWebDAVServer(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IOptionsHandler, OptionsHandler>();
        services.TryAddScoped<IMkColHandler, MkColHandler>();
        services.TryAddScoped<IGetHandler, GetHandler>();
        services.TryAddScoped<IPutHandler, PutHandler>();
        services.TryAddScoped<IDeleteHandler, DeleteHandler>();
        services.TryAddScoped<IPropFindHandler, PropFindHandler>();
        services.TryAddScoped<IPropPatchHandler, PropPatchHandler>();
        services.TryAddScoped<IHeadHandler, GetHandler>();
        services.TryAddScoped<ICopyHandler, CopyHandler>();
        services.TryAddScoped<IMoveHandler, MoveHandler>();
        services.TryAddScoped<ILockHandler, LockHandler>();
        services.TryAddScoped<IUnlockHandler, UnlockHandler>();

        return services;
    }
}
