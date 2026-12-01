# JGUZDV.WebDAVServer

## Normalized endpoint paths

`WebDAVPath` in `JGUZDV.WebDAVServer.AspNetCore` binds directly to minimal API catch-all route parameters:

```csharp
app.MapGet("/dav/{**path}", (WebDAVPath? path) => path?.Value ?? string.Empty);
```

All Class 1 and Class 2 handlers use this type. `Value` (also returned by `ToString()`) is a decoded, root-relative path without leading or trailing slashes. Empty and `.` segments are removed, and `..` removes the preceding segment. For example, `/docs//draft/../hello%20world.txt` becomes `docs/hello world.txt`. A literal `+` remains `+`. An empty parsed path represents the root; use a nullable handler parameter because minimal APIs bind an absent root catch-all value as null without calling `TryParse`.

Binding uses the standard static `TryParse` method on the route value, with no dependency on `RawTarget`, routing prefixes, or server features. Normalization URL-decodes its input, including `%2F` into `/`, before resolving segments. ASP.NET Core may already have decoded parts of that value, so double-encoded input can be decoded again (for example, `%252F` can become `/`). This trade-off is intentional; percent-encoded literals may also fail escape validation after ASP.NET Core decoding.

Paths traversing above the root, malformed percent escapes, backslashes, and control characters are rejected with HTTP 400 when parsing fails. Outside HTTP binding, use `WebDAVPath.Parse(urlEncodedPath)` or `WebDAVPath.TryParse`; `Parse` throws `ArgumentException` for invalid paths, while `TryParse` returns false. Pass `path?.Value ?? string.Empty` to file providers without decoding it again. File-provider configuration paths retain their existing strict validation.

## Composing a file-provider tree

`FileProviderBuilder` creates an `IFileProvider` view with virtual directories and mounted providers. Physical mounts are read-only unless mounted with `MountWritablePhysicalDirectory`.

```csharp
using JGUZDV.WebDAVServer.FileProviders;

using var files = new FileProviderBuilder()
    .MountPhysicalDirectory("/archive", archivePath)
    .MountPhysicalDirectory("/groups", groupsPath)
    .MountWritablePhysicalDirectory("/home", userHomePath)
    .Build();

var root = files.GetDirectoryContents("/");
```

Physical paths must be absolute, and the directories must exist when their mounts are first used. Construct a separate provider for each user when the home directory depends on the authenticated user; do not share a user's provider with other users. `Mount` accepts a factory that creates a provider, optionally using the build's service provider. Each factory result is owned by the mounted tree, so create a new provider rather than returning a DI-owned instance. `AddDirectory` creates an empty virtual directory, including any missing parents.

Register a scoped provider with DI and configure its mounts fluently:

```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddFileProviders()
    .MountPhysicalDirectory("/archive", archivePath)
    .MountWritablePhysicalDirectory("/home", userHomePath);
```

Inject `WebDAVFileProvider` for reads and `IWritableFileProvider` for writes from the appropriate scope. The writable interface resolves to the same scoped `MountedFileProvider`; neither registration replaces the general `IFileProvider` service. Each scope builds its own tree on first resolution and disposes it at the end of the scope. Call `AddFileProviders` only once per service collection, and finish configuring the returned builder before resolving services.

Alternatively, call `Build(serviceProvider)` on a builder to create a tree manually. Each mount factory runs when its mount is first used, and a successfully created provider is reused for that tree. Factories receive the service provider passed to `Build`; keep its scope alive while the mounted provider is used. All factory results are owned and disposed by the mounted provider, so factories must return providers created for this tree rather than DI-owned instances. `Build()` works for physical mounts; a factory that requires services fails explicitly when first used unless `Build(serviceProvider)` was used.

Virtual paths use `/`, may have leading or trailing slashes, and are case-sensitive. Dot segments, backslashes, and empty interior segments are rejected. Mounts and virtual directories take precedence over same-named backing entries; nested mounts take precedence over their parent mount. Each `Build` takes a snapshot of the configuration. Dispose the built provider to release every mount provider it has created.

`Watch` conservatively watches every mounted provider and may signal for changes outside the requested filter. Change notifications depend on the mounted providers. `IWritableFileProvider` exposes `CreateWriteStream` for file creation/replacement. `MountedFileProvider` routes that operation only to writable mounts; read-only mounts and virtual directories reject writes. `MountWritablePhysicalDirectory` creates or replaces files under its existing physical directory. Created physical providers are owned by the mounted provider and disposed with it. This does not implement WebDAV endpoints, access control, or per-user resolution.
