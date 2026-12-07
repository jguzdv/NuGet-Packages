using JGUZDV.WebDAVServer.FileProviders;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Tests;

public class FileProviderBuilderTests
{
    [Fact]
    public void PhysicalMountsExposeVirtualTreeAndFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        var archive = Path.Combine(root, "archive");
        var home = Path.Combine(root, "home");
        Directory.CreateDirectory(archive);
        Directory.CreateDirectory(home);
        try
        {
            File.WriteAllText(Path.Combine(archive, "report.txt"), "archived");
            File.WriteAllText(Path.Combine(home, "notes.txt"), "home");
            using var provider = new FileProviderBuilder()
                .MountPhysicalDirectory("/archive", archive)
                .MountPhysicalDirectory("/home", home)
                .Mount("/groups", () => new FileProviderBuilder().Build())
                .Build();

            Assert.Equal(new[] { "archive", "groups", "home" }, provider.GetDirectoryContents("/").Select(x => x.Name).Order().ToArray());
            Assert.All(provider.GetDirectoryContents("/"), entry => Assert.True(entry.IsDirectory));
            Assert.Equal("archived", Read(provider.GetFileInfo("/archive/report.txt")));
            Assert.Equal("home", Read(provider.GetFileInfo("home/notes.txt")));
            Assert.Empty(provider.GetDirectoryContents("/groups"));
            Assert.False(provider.GetDirectoryContents("/missing").Exists);
            Assert.False(provider.GetFileInfo("/archive/missing").Exists);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void PhysicalMetadataIsLazyAndCachedPerFileInfo()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-metadata-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "file.txt");
        try
        {
            File.WriteAllText(path, "data");
            using var provider = new FileProviderBuilder().MountPhysicalDirectory("/files", root).Build();
            var properties = Assert.IsAssignableFrom<IWebDAVProperties>(provider.GetFileInfo("files/file.txt"));
            var firstWrite = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var secondWrite = firstWrite.AddDays(1);
            File.SetLastWriteTimeUtc(path, firstWrite);
            Assert.Equal(new DateTimeOffset(firstWrite), properties.LastWriteTime);
            File.SetLastWriteTimeUtc(path, secondWrite);
            Assert.Equal(new DateTimeOffset(firstWrite), properties.LastWriteTime);
            Assert.Equal(new DateTimeOffset(secondWrite), Assert.IsAssignableFrom<IWebDAVProperties>(provider.GetFileInfo("files/file.txt")).LastWriteTime);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WritablePhysicalMountCreatesFilesThroughMountedProvider()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var provider = new FileProviderBuilder()
                .MountWritablePhysicalDirectory("/home", root)
                .Build();

            using (var stream = provider.CreateWriteStream("/home/notes.txt"))
            {
                using var writer = new StreamWriter(stream);
                writer.Write("created");
            }

            Assert.Equal("created", File.ReadAllText(Path.Combine(root, "notes.txt")));
            Assert.Throws<ArgumentException>(() => provider.CreateWriteStream("/home/../escape.txt"));

            using var readOnlyProvider = new FileProviderBuilder()
                .MountPhysicalDirectory("/readonly", root)
                .Build();
            Assert.Throws<NotSupportedException>(() => readOnlyProvider.CreateWriteStream("/readonly/notes.txt"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void DeletesFilesAndEmptyDirectoriesWithoutDeletingMounts()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(root, "folder"));
        File.WriteAllText(Path.Combine(root, "folder", "file"), "contents");
        try
        {
            using var provider = new FileProviderBuilder()
                .MountWritablePhysicalDirectory("/home", root)
                .MountPhysicalDirectory("/readonly", root)
                .Build();
            Assert.Throws<NotSupportedException>(() => provider.Delete("home"));
            Assert.Throws<NotSupportedException>(() => provider.Delete("readonly/folder/file"));
            Assert.Throws<IOException>(() => provider.Delete("home/folder"));
            using var physical = new WritablePhysicalFileProvider(root);
            Assert.Throws<NotSupportedException>(() => physical.Delete("/"));
            Assert.Throws<ArgumentException>(() => physical.Delete("folder/../folder/file"));
            Assert.Throws<ArgumentException>(() => physical.Delete("folder/./file"));
            Assert.Throws<ArgumentException>(() => physical.Delete("folder//file"));
            Assert.True(File.Exists(Path.Combine(root, "folder", "file")));
            provider.Delete("home/folder/file");
            Assert.False(File.Exists(Path.Combine(root, "folder", "file")));
            provider.Delete("home/folder");
            Assert.False(Directory.Exists(Path.Combine(root, "folder")));
            Assert.Throws<FileNotFoundException>(() => provider.Delete("home/missing"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WritableProviderCreatesDirectoriesAndEnforcesParentAndMountRules()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var provider = new FileProviderBuilder()
                .MountWritablePhysicalDirectory("/home", root)
                .MountPhysicalDirectory("/readonly", root)
                .Build();
            Assert.Equal(DirectoryCreationResult.Created, provider.CreateDirectory("home/folder"));
            Assert.True(provider.GetFileInfo("home/folder").IsDirectory);
            Assert.True(provider.GetFileInfo("home/folder").Exists);
            Assert.Equal(DirectoryCreationResult.AlreadyExists, provider.CreateDirectory("home/folder"));
            Assert.Equal(DirectoryCreationResult.AlreadyExists, provider.CreateDirectory("home"));
            using var physical = new WritablePhysicalFileProvider(root);
            Assert.Equal(DirectoryCreationResult.AlreadyExists, physical.CreateDirectory("folder"));
            File.WriteAllText(Path.Combine(root, "file"), "contents");
            Assert.Equal(DirectoryCreationResult.AlreadyExists, physical.CreateDirectory("file"));
            Assert.Equal(DirectoryCreationResult.ParentNotFound, provider.CreateDirectory("home/missing/child"));
            Assert.False(Directory.Exists(Path.Combine(root, "missing")));
            Assert.Equal(DirectoryCreationResult.Forbidden, provider.CreateDirectory("readonly/new"));
            Assert.Throws<ArgumentException>(() => provider.CreateDirectory("home/../escape"));
            provider.Dispose();
            Assert.Throws<ObjectDisposedException>(() => provider.CreateDirectory("home/new"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ScopedWebDAVFileProviderWritesToWritableMount()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            var services = new ServiceCollection();
            services.AddWebDAVServer().AddFileProvider(files => files.MountWritablePhysicalDirectory("/home", root));
            using var serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var scope = serviceProvider.CreateScope();
            var provider = scope.ServiceProvider.GetRequiredService<WebDAVFileProvider>();
            using (var stream = provider.CreateWriteStream("/home/notes.txt"))
            {
                using var writer = new StreamWriter(stream);
                writer.Write("created");
            }

            Assert.Equal("created", File.ReadAllText(Path.Combine(root, "notes.txt")));
            Assert.Equal("created", Read(provider.GetFileInfo("/home/notes.txt")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ComposedProvidersExposeNestedMounts()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "data.txt"), "mounted");
            using var provider = new FileProviderBuilder()
                .Mount("/projects", () => new FileProviderBuilder().MountPhysicalDirectory("/team", root).Build())
                .Build();

            Assert.Equal(new[] { "team" }, provider.GetDirectoryContents("projects").Select(x => x.Name));
            Assert.True(provider.GetFileInfo("projects/team").IsDirectory);
            Assert.Equal("mounted", Read(provider.GetFileInfo("projects/team/data.txt")));
            Assert.Throws<NotSupportedException>(() => provider.Delete("projects/team"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("/archive/../secret")]
    [InlineData("/archive//file")]
    [InlineData("/archive\\file")]
    [InlineData("/./archive")]
    public void InvalidPathsAreRejected(string path)
    {
        var builder = new FileProviderBuilder();
        Assert.Throws<ArgumentException>(() => builder.Mount(path, () => new TestProvider()));
        using var provider = builder.Build();
        Assert.False(provider.GetFileInfo(path).Exists);
        Assert.False(provider.GetDirectoryContents(path).Exists);
    }

    [Fact]
    public void BuildCreatesSnapshotAndDuplicateMountsAreRejected()
    {
        var created = new List<TestProvider>();
        var builder = new FileProviderBuilder().Mount("/home/", () =>
        {
            var provider = new TestProvider();
            created.Add(provider);
            return provider;
        });
        using var first = builder.Build();
        Assert.Throws<ArgumentException>(() => builder.Mount("home", () => new TestProvider()));
        builder.Mount("/archive", () => new TestProvider());
        using var second = builder.Build();
        Assert.False(first.GetFileInfo("archive").Exists);
        Assert.True(second.GetFileInfo("archive").IsDirectory);
        first.Watch("**/*");
        Assert.Single(created);
        first.Dispose();
        Assert.True(created[0].Disposed);
        Assert.Throws<ObjectDisposedException>(() => first.GetDirectoryContents("/"));
    }

    [Fact]
    public void MountPathsMustBeRootLevelAndRootMountMustBeExclusive()
    {
        var builder = new FileProviderBuilder();
        Assert.Throws<ArgumentException>(() => builder.Mount("/groups/team", () => new TestProvider()));
        builder.Mount("/groups", () => new TestProvider());
        Assert.Throws<ArgumentException>(() => builder.Mount("/", () => new TestProvider()));
        var rootBuilder = new FileProviderBuilder().Mount("/", () => new TestProvider());
        Assert.Throws<ArgumentException>(() => rootBuilder.Mount("/groups", () => new TestProvider()));
        Assert.Throws<ArgumentException>(() => rootBuilder.Mount("/", () => new TestProvider()));
        using var provider = rootBuilder.Build();
        Assert.True(provider.GetFileInfo("/").IsDirectory);
        Assert.True(provider.GetDirectoryContents("/").Exists);
        Assert.Empty(provider.GetDirectoryContents("/"));
    }

    [Fact]
    public void RootMountDelegatesReadsWritesAndNestedMountProtection()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            using var provider = new FileProviderBuilder()
                .Mount("/", () => new FileProviderBuilder().MountWritablePhysicalDirectory("/home", root).Build())
                .Build();
            Assert.Equal(new[] { "home" }, provider.GetDirectoryContents("/").Select(entry => entry.Name));
            Assert.True(provider.GetFileInfo("home").IsDirectory);
            using (var stream = provider.CreateWriteStream("home/file.txt"))
            {
                using var writer = new StreamWriter(stream);
                writer.Write("created");
            }

            Assert.Equal("created", Read(provider.GetFileInfo("home/file.txt")));
            Assert.Throws<NotSupportedException>(() => provider.Delete("home"));
            provider.Delete("home/file.txt");
            Assert.False(File.Exists(Path.Combine(root, "file.txt")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void WatchSignalsWhenMountedProviderChanges()
    {
        var external = new TestProvider();
        using var provider = new FileProviderBuilder().Mount("/home", () => external).Build();
        var token = provider.Watch("home/*.txt");
        Assert.False(token.HasChanged);
        Assert.Equal("**/*", external.Filter);
        external.Change.Cancel();
        Assert.True(token.HasChanged);
    }

    [Fact]
    public void AddFileProviderRegistersScopedProviderAndUsesScopeForFactories()
    {
        var services = new ServiceCollection();
        using var existingProvider = new TestProvider();
        services.AddSingleton<IFileProvider>(existingProvider);
        var createdMounts = new List<TestProvider>();
        services.AddWebDAVServer().AddFileProvider(files =>
        {
            files.Mount("/home", _ => CreateMount())
                .Mount("/owned", _ => CreateMount());
        });

        TestProvider CreateMount()
        {
            var provider = new TestProvider();
            createdMounts.Add(provider);
            return provider;
        }
        using var root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var firstScope = root.CreateScope();
        using var secondScope = root.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>();
        var second = secondScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>();

        Assert.Empty(createdMounts);
        Assert.Same(existingProvider, firstScope.ServiceProvider.GetRequiredService<IFileProvider>());
        Assert.Same(first, firstScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>());
        
        Assert.NotSame(first, second);
        Assert.True(first.GetFileInfo("/owned").IsDirectory);
        Assert.Equal(new[] { "home", "owned" }, first.GetDirectoryContents("/").Select(x => x.Name).Order().ToArray());
        Assert.Empty(createdMounts);
        var token = first.Watch("**/*");
        Assert.False(token.HasChanged);
        var firstScopeMounts = createdMounts.Take(2).ToArray();
        Assert.All(firstScopeMounts, mount => Assert.Equal("**/*", mount.Filter));
        firstScopeMounts[0].Change.Cancel();
        Assert.True(token.HasChanged);
        Assert.Equal(2, createdMounts.Count);
        firstScope.Dispose();
        Assert.All(firstScopeMounts, mount => Assert.True(mount.Disposed));
        Assert.Throws<ObjectDisposedException>(() => first.GetDirectoryContents("/"));
        Assert.True(second.GetDirectoryContents("/").Exists);
        Assert.Equal(2, createdMounts.Count);
    }

    [Fact]
    public void WebDAVBuilderAddFileProviderConfigurationFailuresDoNotRegisterProviders()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer();
        var failure = new InvalidOperationException("Invalid mount configuration.");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => builder.AddFileProvider(_ => throw failure)));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(MountedFileProvider));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(WebDAVFileProvider));
        Assert.Same(builder, builder.AddFileProvider(_ => { }));
    }

    [Fact]
    public void WebDAVBuilderAddFileProviderConfiguresOnceAndPreservesScopedMountOwnership()
    {
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer();
        var configureCalls = 0;
        var mounts = new List<TestProvider>();
        var factoryScopes = new List<IServiceProvider>();
        var result = builder.AddFileProvider(files =>
        {
            configureCalls++;
            files.Mount("/home", scope =>
            {
                factoryScopes.Add(scope);
                var mount = new TestProvider();
                mounts.Add(mount);
                return mount;
            });
        });

        Assert.Same(builder, result);
        Assert.Same(builder, result.AddClass2Support());
        Assert.Equal(1, configureCalls);
        using var root = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var firstScope = root.CreateScope();
        using var secondScope = root.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>();
        var second = secondScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>();
        Assert.Same(first, firstScope.ServiceProvider.GetRequiredService<WebDAVFileProvider>());
        Assert.NotSame(first, second);
        Assert.Equal(new[] { "home" }, first.GetDirectoryContents("/").Select(entry => entry.Name));
        Assert.Empty(mounts);
        first.Watch("**/*");
        second.Watch("**/*");
        Assert.Equal(2, mounts.Count);
        Assert.Same(firstScope.ServiceProvider, factoryScopes[0]);
        Assert.Same(secondScope.ServiceProvider, factoryScopes[1]);
        firstScope.Dispose();
        Assert.True(mounts[0].Disposed);
        Assert.False(mounts[1].Disposed);
        secondScope.Dispose();
        Assert.True(mounts[1].Disposed);
        Assert.Equal(1, configureCalls);
    }

    [Fact]
    public void WebDAVBuilderAddFileProviderRejectsNullArgumentsBeforeRegistration()
    {
        Assert.Throws<ArgumentNullException>(() => WebDAVServiceCollectionExtensions.AddFileProvider(null!, _ => { }));
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer();
        Assert.Throws<ArgumentNullException>(() => builder.AddFileProvider(null!));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(MountedFileProvider));
        Assert.Same(builder, builder.AddFileProvider(_ => { }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WebDAVBuilderAddFileProviderRejectsDuplicateRegistration(bool useAnotherBuilder)
    {
        var services = new ServiceCollection();
        var builder = services.AddWebDAVServer().AddFileProvider(_ => { });
        var duplicate = useAnotherBuilder ? services.AddWebDAVServer() : builder;

        var callbackInvoked = false;
        Assert.Throws<InvalidOperationException>(() => duplicate.AddFileProvider(_ => callbackInvoked = true));
        Assert.False(callbackInvoked);
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(MountedFileProvider));
    }

    [Fact]
    public void FactoryMountCreatesSeparateOwnedProviderInstancesPerBuild()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        using var firstScope = services.CreateScope();
        using var secondScope = services.CreateScope();
        var created = new List<TestProvider>();
        var builder = new FileProviderBuilder().Mount("/home", _ =>
        {
            var provider = new TestProvider();
            created.Add(provider);
            return provider;
        });
        using var first = builder.Build(firstScope.ServiceProvider);
        using var second = builder.Build(secondScope.ServiceProvider);

        Assert.Empty(created);
        first.Watch("**/*");
        var firstProvider = Assert.Single(created);
        Assert.Equal("**/*", firstProvider.Filter);
        second.Watch("**/*");
        var secondProvider = created[1];
        Assert.Equal("**/*", secondProvider.Filter);
        Assert.NotSame(firstProvider, secondProvider);
        first.Dispose();
        Assert.True(firstProvider.Disposed);
        Assert.False(secondProvider.Disposed);
    }

    [Fact]
    public void FactoryMountsAreLazyAndValidateFactoryResultsOnUse()
    {
        var factoryCalls = 0;
        var created = new TestProvider();
        var builder = new FileProviderBuilder().Mount("/home", () =>
        {
            factoryCalls++;
            return created;
        });
        using (var provider = builder.Build())
        {
            Assert.True(provider.GetDirectoryContents("/").Exists);
            Assert.Equal(0, factoryCalls);
            Assert.False(provider.GetFileInfo("/home/file.txt").Exists);
            Assert.Equal(1, factoryCalls);
            Assert.False(provider.GetFileInfo("/home/other.txt").Exists);
            Assert.Equal(1, factoryCalls);
            Assert.False(created.Disposed);
        }
        Assert.True(created.Disposed);

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
        Assert.Throws<ArgumentNullException>(() => new FileProviderBuilder().Mount("/home", (Func<IServiceProvider, IFileProvider>)null!));
        using var services = new ServiceCollection().BuildServiceProvider();
        using var invalidProvider = new FileProviderBuilder().Mount("/home", _ => null!).Build(services);
        Assert.Throws<InvalidOperationException>(() => invalidProvider.GetFileInfo("/home/file.txt"));
        using var providerWithoutServices = new FileProviderBuilder().Mount("/home", _ => new TestProvider()).Build();
        Assert.Throws<InvalidOperationException>(() => providerWithoutServices.GetFileInfo("/home/file.txt"));
    }

    [Fact]
    public void FactoryResultsAreDisposedOnlyWhenCreatedAndFailuresSurfaceOnUse()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var owned = new TestProvider();
        using (var provider = new FileProviderBuilder().Mount("/home", _ => owned).Build(services))
        {
            Assert.False(owned.Disposed);
            Assert.False(provider.GetFileInfo("/home/file.txt").Exists);
            Assert.False(owned.Disposed);
        }
        Assert.True(owned.Disposed);

        var createdBeforeFailure = new TestProvider();
        using var providerWithFailingMounts = new FileProviderBuilder()
            .Mount("/first", _ => createdBeforeFailure)
            .Mount("/second", _ => throw new InvalidOperationException("factory failed"))
            .Build(services);
        Assert.False(providerWithFailingMounts.GetFileInfo("/first/file.txt").Exists);
        Assert.False(createdBeforeFailure.Disposed);
        var error = Assert.Throws<InvalidOperationException>(() => providerWithFailingMounts.GetFileInfo("/second/file.txt"));
        Assert.Equal("factory failed", error.Message);
        providerWithFailingMounts.Dispose();
        Assert.True(createdBeforeFailure.Disposed);
    }

    private static string Read(IFileInfo file)
    {
        Assert.True(file.Exists);
        using var reader = new StreamReader(file.CreateReadStream());
        return reader.ReadToEnd();
    }

    private sealed class TestProvider : IFileProvider, IDisposable
    {
        public CancellationTokenSource Change { get; } = new();
        public string? Filter { get; private set; }
        public bool Disposed { get; private set; }
        public IFileInfo GetFileInfo(string subpath) => new NotFoundFileInfo(subpath);
        public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;
        public IChangeToken Watch(string filter)
        {
            Filter = filter;
            return new CancellationChangeToken(Change.Token);
        }
        public void Dispose()
        {
            Disposed = true;
            Change.Dispose();
        }
    }
}
