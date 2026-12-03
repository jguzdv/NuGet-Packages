using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Registers a configured mounted file provider with dependency injection.</summary>
public static class FileProviderServiceCollectionExtensions
{
    /// <summary>Registers a scoped mounted file provider and returns its builder for configuration.</summary>
    public static FileProviderBuilder AddFileProviders(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(MountedFileProvider)))
        {
            throw new InvalidOperationException("A mounted file provider is already registered.");
        }

        var builder = new FileProviderBuilder();
        services.AddOptions();
        services.TryAddScoped<IEntityTagGenerator, PrefixEntityTagGenerator>();
        services.AddScoped(sp => builder.Build(sp));
        services.AddScoped<WebDAVFileProvider>();
        return builder;
    }
}

/// <summary>Builds a virtual directory tree containing mounted file providers.</summary>
public sealed class FileProviderBuilder
{
    private readonly Dictionary<string, Func<IServiceProvider?, IFileProvider>> mounts = new(StringComparer.Ordinal);

    /// <summary>Mounts a provider created by a factory. The mounted provider owns and disposes the result.</summary>
    public FileProviderBuilder Mount(string path, Func<IFileProvider> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return AddMount(path, _ => factory() ?? throw new InvalidOperationException("A mount factory returned null."));
    }

    /// <summary>Mounts a provider created using the service provider passed to <see cref="Build(IServiceProvider)"/>.</summary>
    /// <param name="path">The virtual mount path.</param>
    /// <param name="factory">Creates a new provider for this mount. The mounted provider owns and disposes the result.</param>
    public FileProviderBuilder Mount(string path, Func<IServiceProvider, IFileProvider> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return AddMount(path, services =>
        {
            if (services is null)
            {
                throw new InvalidOperationException("A service provider is required to create this mount. Use Build(IServiceProvider).");
            }

            return factory(services) ?? throw new InvalidOperationException("A mount factory returned null.");
        });
    }

    /// <summary>Mounts a physical directory. The built provider owns the physical provider.</summary>
    public FileProviderBuilder MountPhysicalDirectory(string path, string physicalPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(physicalPath);
        if (!Path.IsPathFullyQualified(physicalPath))
        {
            throw new ArgumentException("The physical path must be absolute.", nameof(physicalPath));
        }

        return AddMount(path, _ => new PhysicalFileProvider(physicalPath));
    }

    /// <summary>Mounts a writable physical directory. The built provider owns the physical provider.</summary>
    public FileProviderBuilder MountWritablePhysicalDirectory(string path, string physicalPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(physicalPath);
        if (!Path.IsPathFullyQualified(physicalPath))
        {
            throw new ArgumentException("The physical path must be absolute.", nameof(physicalPath));
        }

        return AddMount(path, _ => new WritablePhysicalFileProvider(physicalPath));
    }

    /// <summary>Builds an independent snapshot of the configured tree. Mount factories run when their provider is first used.</summary>
    public MountedFileProvider Build() => BuildCore(null);

    /// <summary>Builds an independent snapshot, passing the supplied service provider to mount factories when their providers are first used.</summary>
    public MountedFileProvider Build(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        return BuildCore(serviceProvider);
    }

    private MountedFileProvider BuildCore(IServiceProvider? serviceProvider)
    {
        return new MountedFileProvider(
            new Dictionary<string, Func<IServiceProvider?, IFileProvider>>(mounts, StringComparer.Ordinal),
            serviceProvider);
    }

    private FileProviderBuilder AddMount(string path, Func<IServiceProvider?, IFileProvider> factory)
    {
        var normalized = VirtualPath.NormalizeConfigurationPath(path);
        if (normalized.Contains('/'))
        {
            throw new ArgumentException("Mount paths must be the root or a single root-level name.", nameof(path));
        }

        if ((normalized.Length == 0 && mounts.Count != 0) || (normalized.Length != 0 && mounts.ContainsKey(string.Empty)))
        {
            throw new ArgumentException("A root mount cannot be combined with other mounts.", nameof(path));
        }

        if (!mounts.TryAdd(normalized, factory))
        {
            throw new ArgumentException("A provider is already mounted at this path.", nameof(path));
        }

        return this;
    }
}
