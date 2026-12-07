using JGUZDV.AspNetCore.Authentication.Cookies;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Provides extension methods for configuring cookie authentication to store tickets in a distributed cache.
/// </summary>
public static class DistributedCacheTicketStoreExtensions
{
    /// <summary>
    /// Configures the cookie authentication scheme to store authentication tickets in the distributed cache.
    /// </summary>
    /// <param name="builder">The authentication builder to add the distributed ticket store to.</param>
    /// <param name="cookieSchemaName">The name of the cookie authentication scheme to configure.</param>
    /// <returns>The authentication builder.</returns>
    public static AuthenticationBuilder AddCookieDistributedTicketStore(this AuthenticationBuilder builder,
        string cookieSchemaName = CookieAuthenticationDefaults.AuthenticationScheme)
    {
        builder.Services.AddOptions<CookieAuthenticationOptions>(cookieSchemaName)
            .PostConfigure<IDistributedCache>((opt, distributedCache) => {
                opt.SessionStore = new DistributedCacheTicketStore(distributedCache, opt.TicketDataFormat);
            });

        return builder;
    }
}
