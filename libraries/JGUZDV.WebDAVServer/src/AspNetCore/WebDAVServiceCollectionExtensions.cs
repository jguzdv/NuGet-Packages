using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Handlers;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers WebDAV request handlers and capabilities with dependency injection.</summary>
public static class WebDAVServiceCollectionExtensions
{
    /// <summary>Registers replaceable, scoped handlers for WebDAV class 1 methods.</summary>
    /// <param name="services">The service collection to add the WebDAV handlers to.</param>
    /// <returns>The WebDAV server builder for configuring services and capabilities.</returns>
    public static WebDAVServerBuilder AddWebDAVServer(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<WebDAVServerOptions>();
        services.AddHttpContextAccessor();
        services.TryAddScoped<IWebDAVUserAgentAccessor, WebDAVUserAgentAccessor>();
        services.TryAddScoped<IAllPropNameProvider, AllPropNameProvider>();
        services.TryAddScoped<IOptionsHandler, OptionsHandler>();
        services.TryAddScoped<IMkColHandler, MkColHandler>();
        services.TryAddScoped<IGetHandler, GetHandler>();
        services.TryAddScoped<IPutHandler, PutHandler>();
        services.TryAddScoped<IDeleteHandler, DeleteHandler>();
        services.TryAddScoped<IPropFindHandler, PropFindHandler>();
        services.TryAddScoped<IPropPatchHandler, PropPatchHandler>();
        services.TryAddScoped<IHeadHandler, GetHandler>();
        services.TryAddScoped<TransferHandler>();
        services.TryAddScoped<ICopyHandler, CopyHandler>();
        services.TryAddScoped<IMoveHandler, MoveHandler>();

        return new WebDAVServerBuilder(services);
    }

    /// <summary>Registers a scoped file provider and configures its mounts immediately.</summary>
    /// <param name="builder">The WebDAV server builder.</param>
    /// <param name="configure">Configures the mounted file-provider tree.</param>
    /// <returns>The WebDAV server builder for further configuration.</returns>
    public static WebDAVServerBuilder AddFileProvider(this WebDAVServerBuilder builder, Action<FileProviderBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(MountedFileProvider)))
        {
            throw new InvalidOperationException("A mounted file provider is already registered.");
        }

        var files = new FileProviderBuilder();
        configure(files);
        builder.Services.TryAddScoped<IEntityTagGenerator, PrefixEntityTagGenerator>();
        builder.Services.AddScoped(services => files.Build(services));
        builder.Services.AddScoped<WebDAVFileProvider>();
        return builder;
    }

    /// <summary>Enables WebDAV class 2 support using the default LOCK and UNLOCK handlers.</summary>
    /// <param name="builder">The WebDAV server builder returned by <see cref="AddWebDAVServer(IServiceCollection)"/>.</param>
    /// <returns>The WebDAV server builder for further configuration.</returns>
    public static WebDAVServerBuilder AddClass2Support(this WebDAVServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOptions<WebDAVServerOptions>().Configure(settings =>
        {
            settings.SupportsClass2 = true;
            if (!settings.SupportedLocks.Contains(WebDAVLockScope.Exclusive))
            {
                settings.SupportedLocks.Add(WebDAVLockScope.Exclusive);
            }

            if (!settings.SupportedLocks.Contains(WebDAVLockScope.Shared))
            {
                settings.SupportedLocks.Add(WebDAVLockScope.Shared);
            }
        })
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.LockCacheKey), "A WebDAV lock cache key is required.")
            .Validate(settings => settings.LockTimeout >= TimeSpan.FromSeconds(1) && settings.LockTimeout <= TimeSpan.FromDays(365),
                "The WebDAV lock timeout must be between one second and 365 days.");
        builder.Services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        builder.Services.TryAddSingleton<DistributedCacheWebDAVLockStore>();
        builder.Services.TryAddScoped<IWebDAVLockDiscovery, WebDAVLockDiscovery>();
        builder.Services.TryAddScoped<WebDAVLockValidator>();
        builder.Services.TryAddScoped<ILockHandler, LockHandler>();
        builder.Services.TryAddScoped<IUnlockHandler, UnlockHandler>();
        return builder;
    }

    /// <summary>Enables WebDAV class 2 support using the specified LOCK and UNLOCK handlers.</summary>
    /// <typeparam name="TLockHandler">The handler that implements LOCK requests.</typeparam>
    /// <typeparam name="TUnlockHandler">The handler that implements UNLOCK requests.</typeparam>
    /// <param name="builder">The WebDAV server builder returned by <see cref="AddWebDAVServer(IServiceCollection)"/>.</param>
    /// <returns>The WebDAV server builder for further configuration.</returns>
    public static WebDAVServerBuilder AddClass2Support<TLockHandler, TUnlockHandler>(this WebDAVServerBuilder builder)
        where TLockHandler : class, ILockHandler
        where TUnlockHandler : class, IUnlockHandler
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddOptions<WebDAVServerOptions>().Configure(settings => settings.SupportsClass2 = true);
        builder.Services.RemoveAll<ILockHandler>();
        builder.Services.RemoveAll<IUnlockHandler>();
        builder.Services.AddScoped<ILockHandler, TLockHandler>();
        builder.Services.AddScoped<IUnlockHandler, TUnlockHandler>();
        return builder;
    }
}
