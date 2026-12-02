namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Configures WebDAV server services and capabilities.</summary>
public sealed class WebDAVServerBuilder
{
    internal WebDAVServerBuilder(IServiceCollection services)
    {
        Services = services;
    }

    /// <summary>Gets the service collection used to configure the WebDAV server.</summary>
    public IServiceCollection Services { get; }
}
