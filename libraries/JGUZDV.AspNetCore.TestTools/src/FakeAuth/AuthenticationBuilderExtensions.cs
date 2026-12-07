using JGUZDV.AspNetCore.TestTools.FakeAuth;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Provides extension methods for registering fake authentication with an authentication builder.
/// </summary>
public static class FakeAuthenticationBuilderExtensions
{
    /// <summary>
    /// Adds the fake authentication scheme.
    /// </summary>
    /// <param name="builder">The authentication builder to add the scheme to.</param>
    /// <param name="setupAction">An optional action to configure the fake authentication options.</param>
    /// <returns>The authentication builder.</returns>
    public static AuthenticationBuilder AddFakeAuth(this AuthenticationBuilder builder,
        Action<FakeAuthenticationOptions>? setupAction = null)
    {
        builder.AddScheme<FakeAuthenticationOptions, FakeAuthenticationHandler>(FakeAuthDefaults.AuthenticationScheme, setupAction ?? (_ => { }));

        return builder;
    }

    /// <summary>
    /// Adds the fake authentication scheme to the authentication builder.
    /// </summary>
    /// <param name="builder">The authentication builder to add the scheme to.</param>
    /// <param name="authenticationScheme">The authentication scheme name, or <see langword="null"/> to use the default scheme.</param>
    /// <param name="setupAction">An action to configure the fake authentication options, or <see langword="null"/> to use the default
    /// configuration.</param>
    /// <returns>The authentication builder.</returns>
    public static AuthenticationBuilder AddFakeAuth(this AuthenticationBuilder builder,
        string? authenticationScheme = null,
        Action<FakeAuthenticationOptions>? setupAction = null)
    {
        builder.AddScheme<FakeAuthenticationOptions, FakeAuthenticationHandler>(authenticationScheme ?? FakeAuthDefaults.AuthenticationScheme, setupAction ?? (_ => { }));

        return builder;
    }
}

/// <summary>
/// Provides extension methods for configuring Fake-Auth and checking whether it is enabled.
/// </summary>
/// <remarks>Use Fake-Auth only in development and when explicitly enabled in configuration.</remarks>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Use this to configure and use Fake-Auth as defined in configSection.
    /// Always check for Environment.IsDevelopment AND ShouldUseFakeAuth before calling this.
    /// Add a ConfigSection "FakeAuth" containing "Claims" with "Type" and "Value" to modify the contents
    /// </summary>
    public static AuthenticationBuilder AddFakeAuth(this IServiceCollection services, string configSectionPath = "FakeAuth")
    {
        var authOptions = services.AddOptions<FakeAuthenticationOptions>(FakeAuthDefaults.AuthenticationScheme)
            .BindConfiguration(configSectionPath);

        return services.AddAuthentication(opts =>
        {
            opts.DefaultScheme =
                opts.DefaultAuthenticateScheme =
                opts.DefaultChallengeScheme =
                opts.DefaultForbidScheme =
                opts.DefaultSignInScheme =
                opts.DefaultSignOutScheme =
                FakeAuthDefaults.AuthenticationScheme;
        })
            .AddScheme<FakeAuthenticationOptions, FakeAuthenticationHandler>(FakeAuthDefaults.AuthenticationScheme, null);
    }

    /// <summary>
    /// Determines whether fake authentication is enabled.
    /// </summary>
    /// <param name="config">The configuration to read.</param>
    /// <param name="configPath">The configuration key to check.</param>
    /// <returns>true if the configured value is "true", ignoring case; otherwise, false.</returns>
    public static bool ShouldUseFakeAuth(this IConfiguration config, string configPath = "FakeAuth:IsEnabled")
        => config[configPath]?.Equals("true", StringComparison.OrdinalIgnoreCase) ?? false;
}
