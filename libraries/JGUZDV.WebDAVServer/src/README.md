# JGUZDV.WebDAVServer

## Logging

The server uses `ILogger` and source-generated messages. Enable Debug logging for `JGUZDV.WebDAVServer` to see rejected GET/HEAD/PROPFIND reads, lock validation failures and conflicts, rejected updates to protected properties, and Windows impersonating provider creation. Resource diagnostics include the decoded path relative to the WebDAV mount. Read I/O and access failures (including GET/HEAD response streaming) and malformed property XML are logged at Warning and rethrown unchanged. Request-level logging and timing are left to the host's HTTP logging configuration. A 207 successful HTTP response can contain per-property errors, including protected-property rejections. Paths and exception details can contain sensitive information; configure log access and retention accordingly. Message fields do not include query strings, request bodies, identities, or lock tokens. Other ASP.NET Core logging may include request details, depending on host configuration.

## WebDAV XML models

`Models\WebDAV` contains the `XmlSerializer` models and `WebDAV.xsd`. The models were originally generated with Xsd.exe and have since been renamed and maintained by hand. Their XML serialization attributes preserve WebDAV element names; they do not themselves validate XML against the schema.

PROPFIND, PROPPATCH, and LOCK endpoints deserialize request bodies into `PropFind`, `PropertyUpdate`, and `LockInfo` respectively, and pass them to the corresponding handler. These types expose `BindAsync`, so they can also be used as parameters in custom minimal API endpoints. Declare the parameter nullable to accept an empty body as null, or non-nullable to reject it with 400. An empty PROPFIND body is passed as null (the handler should treat it as allprop); an empty LOCK body is passed as null for lock refresh. PROPPATCH requires a body. Existing custom implementations of these three handler interfaces must accept the new model argument.

Non-empty XML bodies are limited to 1 MiB. When a Content-Type is supplied it must be `application/xml`, `text/xml`, or a `+xml` media type; an absent Content-Type is accepted for compatibility with older WebDAV clients. Malformed XML, an incorrect root element or namespace, a prohibited DTD, or a missing required body returns 400; unsupported media types or character sets return 415 and oversized bodies return 413. Invalid non-empty bodies cause `BindAsync` to throw `BadHttpRequestException` with the corresponding status; applications with exception-handling middleware should preserve that status. A byte-order mark takes precedence over the HTTP charset; without either, the XML declaration determines the encoding. `XmlSerializer` is not schema validation and can ignore unknown elements; handlers remain responsible for validating the request's WebDAV semantics, including choices and required properties.

A handler can return `WebDAVXml.Result(model, StatusCodes.Status207MultiStatus)` for an XML response. It serializes the model as UTF-8 `application/xml`; use the status appropriate to the operation. For example, return a `MultiStatus` for a 207 response or a `Prop` for a successful lock response. The result serializes the supplied model; it does not check whether that model is schema-valid.

For WebDAV errors, use `WebDAVErrorResult.Create(error, statusCode)` with an `Error` model, or `WebDAVErrorResult.PropFindFiniteDepth()` for the 403 finite-depth precondition. These use the same XML serializer and response format as `WebDAVXml.Result`.

## Request handlers and endpoints

Register the handlers and desired capabilities before building the application, then map the WebDAV endpoints:

```csharp
using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;

builder.Services.AddDistributedSqlServerCache(options =>
{
    options.ConnectionString = builder.Configuration.GetConnectionString("WebDAVCache");
    options.SchemaName = "dbo";
    options.TableName = "WebDAVCache";
});
builder.Services.AddWebDAVServer()
    .AddFileProvider(files =>
    {
        files.MountWritablePhysicalDirectory("/archive", archivePath);
    })
    .AddClass2Support();
var app = builder.Build();
app.MapWebDav("/dav");
```

`MapWebDav` maps all class 1 and class 2 methods through internal mapping helpers. Chain `AddClass2Support` from the `WebDAVServerBuilder` returned by `AddWebDAVServer` to configure `WebDAVServerOptions.SupportsClass2` through the options system. It registers default LOCK and UNLOCK handlers, or accepts custom handler types with `AddClass2Support<TLockHandler, TUnlockHandler>()`; without it, OPTIONS advertises DAV class 1 only. Each endpoint resolves its own interface from `JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction` (`IOptionsHandler`, `IMkColHandler`, `IGetHandler`, `IPutHandler`, `IDeleteHandler`, `IPropFindHandler`, `IPropPatchHandler`, `IHeadHandler`, `ICopyHandler`, `IMoveHandler`, `ILockHandler`, or `IUnlockHandler`). Its `HandleAsync` method receives a non-nullable normalized `WebDAVPath`, a method-specific request headers object, and request cancellation token, and returns a `Task<IResult>`. The three XML request handlers also receive their deserialized model as described above. PUT, MKCOL, DELETE, COPY and MOVE receive the unbuffered request body stream; the host retains ownership of that stream. PROPFIND headers carry the request href, and COPY and MOVE headers carry the resolved destination path (null for an invalid or out-of-scope destination). Handler interfaces do not receive `HttpContext`.

The default `CopyHandler` and `MoveHandler` share a scoped `TransferHandler`, registered by `AddWebDAVServer`. When constructing either handler directly, supply a `TransferHandler` rather than the file provider and lock services separately.

Header models live in `JGUZDV.WebDAVServer.Models.WebDAV.Headers`; each provides `BindAsync` and can also be used in custom minimal API endpoints, for example `app.MapGet("/headers", (GetHeaders headers) => headers.Range.ToString())`. Common conditional headers are available on every model. `If` is parsed into tagged or untagged lists of state-token and entity-tag conditions; resource tags are not resolved against the request URI. COPY and MOVE expose Destination, Overwrite and Depth; LOCK exposes Depth and ordered Timeout preferences, including unrecognized extensions; UNLOCK exposes Lock-Token. PUT and MKCOL expose content metadata, and GET and HEAD expose Range and If-Range. Standard HTTP conditions, Range, Destination and content type are preserved as raw `StringValues`; their validation and interpretation remain the handler's responsibility. Missing optional WebDAV headers are null, except PROPFIND Depth, which defaults to infinity. Invalid If, Depth, Overwrite, Timeout or Lock-Token values are rejected with HTTP 400 during binding before the handler runs. Method-specific requirements and allowed Depth values must still be checked by the handler. Binding conditions does not evaluate them or enforce locks; custom handlers must do that themselves. The default GET and HEAD result uses the supplied headers with ASP.NET Core's HTTP range and conditional response processing. It rejects WebDAV `If` with 501 because the default handler cannot evaluate lock or resource conditions.

GET and HEAD use the same default handler implementation to serve files through `WebDAVFileProvider`; directories and missing paths return 404. PROPFIND supports depth 0 and 1, allprop, propname, and explicit properties for creationdate, displayname, resourcetype, getlastmodified, getcontentlength, getcontenttype, getetag, lockdiscovery, and supportedlock, when the relevant metadata or lock state is available. Collections report `httpd/unix-directory` as their content type. Unknown or unavailable requested properties are returned in a 404 propstat. Physical resources and custom `IFileInfo` objects implementing `IWebDAVProperties` expose available values as `Win32CreationTime`, `Win32LastAccessTime`, `Win32LastModifiedTime`, and `Win32FileAttributes` in the `urn:schemas-microsoft-com:` namespace. Times use UTC HTTP-date format and attributes use eight hexadecimal digits. Physical values reflect filesystem and operating-system limitations; virtual mount points do not have these properties. By default allprop includes the Microsoft properties for recognized Microsoft clients only; explicit requests, include, and propname are not filtered. Register a custom `IAllPropNameProvider` to change the selection, or `IWebDAVUserAgentAccessor` to change classification. User-Agent is client-controlled and must not be used for authorization. Custom providers return null when metadata is unavailable. The impersonating provider reads metadata under its token. These live properties are read-only, so this is not full Microsoft Extensions compliance. Infinite depth (including an omitted Depth header) is rejected with 403 and `DAV:propfind-finite-depth`. `DepthHeaderParser.TryParse` exposes the same parsing behavior for other consumers. MKCOL creates an empty collection in a writable mount and requires an existing parent. It returns 201 on creation, 405 for an existing target, 409 for a missing or non-directory parent, 403 for a read-only mount, and 415 for a non-empty body. On a missing target, If-Match fails with 412 and If-None-Match succeeds; malformed entity tags return 400. With class-2 support enabled, MKCOL evaluates WebDAV `If` and checks cached locks as described below; otherwise it rejects `If` with 501. MKCOL does not implement extended MKCOL bodies. Register a provider using `AddWebDAVServer().AddFileProvider(...)` before using these default handlers. OPTIONS returns 200 with DAV and Allow headers reflecting `WebDAVServerOptions.SupportsClass2`; LOCK and UNLOCK are implemented when class-2 support is enabled. Path binding rejects invalid paths with HTTP 400 before invoking a handler.

PROPPATCH stores dead properties as XML in `<filename>.webdavprops` beside a file, or `_.webdavprops` within a collection. The last removal deletes the sidecar. Names ending in `.webdavprops` are reserved, hidden from WebDAV listings and inaccessible through the mapped endpoints; existing files with these names can be treated as metadata. COPY, MOVE and DELETE maintain sidecars, and overwriting a file with PUT preserves its properties. Protected live-property changes fail the entire PROPPATCH. Sidecars are written through the writable provider's `CreateWriteStream` method. Writing is not atomic: an interrupted or failed write can leave an incomplete sidecar. Concurrent reads and updates, including those within a single server process, are not coordinated and can fail or lose updates. COPY, MOVE, DELETE and lock checks are not transactional with property changes.

`IWebDAVProperties` allows custom `IFileInfo` implementations to provide a creation date, last access and write times, and file attributes. Each optional value can be unavailable independently; requested unavailable properties return 404. The standard and Microsoft creation dates share the same value. Physical resources lazily cache filesystem metadata per file-info instance, including initialization failures; retrieve a new instance to observe later changes. Other `IFileInfo` properties and entity tags are not part of this snapshot. Physical files use a weak SHA-256 entity tag derived from file length, UTC last-modified ticks, and a bounded prefix. `WebDAVServerOptions.EntityTagPrefixBytes` defaults to 4096 and can be set to any non-negative byte count; zero uses metadata only. For example, configure it with `services.Configure<WebDAVServerOptions>(options => options.EntityTagPrefixBytes = 8192)`. GET, HEAD, and PROPFIND use the same validator; it reads at most the configured prefix asynchronously on each request. Changes beyond the prefix can go undetected if size and modification time are preserved. Weak ETags cannot be used for strong comparisons such as `If-Match` or `If-Range`. `IEntityTagGenerator` is a replaceable scoped service registered by `AddFileProvider`; register a custom implementation before that call to change generation for GET, HEAD, and PROPFIND, including for virtual resources. `GetEntityTagAsync` receives the file info and a cancellation token, and must return a valid HTTP entity tag matching the GET representation, or null when unavailable. The default generator opens and disposes its own stream, independently of the GET response stream. Concurrent external writes are not coordinated with hashing or streaming, so applications requiring snapshot-consistent validators should provide a suitable provider and custom handler. Virtual resources without creation times or validators report those properties as unavailable.

### Best-effort distributed locking

`AddClass2Support()` registers cache-backed LOCK/UNLOCK handlers, asynchronous `IWebDAVLockDiscovery`, and `WebDAVLockValidator`. It advertises exclusive and shared write locks in `WebDAVServerOptions.SupportedLocks`. Register your own shared `IDistributedCache`; no cache is silently installed. The SQL example above requires the host's `Microsoft.Extensions.Caching.SqlServer` package and an initialized distributed-cache table. Other `IDistributedCache` providers also work. `AddDistributedMemoryCache` is suitable for single-process deployments and tests only. Cache failures propagate as errors rather than granting locks or treating the store as empty.

Configure `WebDAVServerOptions.LockCacheKey` (default `JGUZDV.WebDAVServer:Locks:v1`) uniquely for each logical resource namespace. Locks use normalized absolute physical paths resolved from the request-scoped provider, not WebDAV paths, so distinct user-specific physical roots remain independent and mounts exposing the same physical path share locks. All replicas serving the same resources must use identical physical paths, cache key, timeout and case settings. `LockPathsCaseSensitive` defaults to false for SMB/Windows shares; set it to true for case-sensitive storage. Path normalization is lexical: symbolic links, hard links and differently named network shares are not resolved as aliases. Purely virtual resources without a physical path cannot use the default locks: LOCK/UNLOCK and protected writes return 501 when their required physical paths cannot be resolved, and lock discovery is unavailable. Use custom handlers and lock discovery for virtual resources.

Physical paths come directly from `IFileInfo.PhysicalPath`, including through impersonating providers. A missing, relative, or invalid physical path cannot be used for locking. Virtual mount points have no physical path and cannot themselves be locked; physical children remain lockable.

This changes the lock registry format from logical paths to physical paths. Before upgrading, stop all old replicas and wait for existing locks to expire (or clear the lock cache only when it is safe to invalidate them). Active legacy entries cause an explicit error rather than being silently ignored; do not run old and new implementations against the same registry concurrently.

LOCK supports exclusive/shared write locks with Depth 0 or infinity (the default), returns 200 for existing resources, and creates an empty file with 201 for a missing resource with a writable, existing parent. Conflicting locks return 423. The response includes a `Lock-Token` header and DAV lock discovery XML containing the scope, depth, owner, token, root href and remaining timeout. An empty-body LOCK refreshes exactly one lock rooted at the request's physical resource using a positive token in `If`; missing, expired or mismatching tokens return 412. Refresh does not return a new Lock-Token header. UNLOCK requires `Lock-Token`, returns 204 on success, 400 when missing, and 409 with `DAV:lock-token-matches-request-uri` for an unknown token or wrong physical root. Unlocking a newly created file leaves the file in place.

`LockTimeout` defaults to 30 minutes and is both the default and maximum lifetime (valid configuration range: one second to 365 days). The first supported positive `Second-N` or `Infinite` preference is honored, capped at this limit; unsupported/zero preferences fall back to the default. Expiration uses the injectable `TimeProvider` and is checked on every read. PROPFIND reports active and inherited locks through `GetActiveLocksAsync(path, cancellationToken)`; custom discovery implementations must implement this asynchronous API.

PUT, MKCOL, DELETE, COPY, MOVE and PROPPATCH evaluate tagged/untagged WebDAV `If` lists, including state tokens, entity tags and `Not`. Conditions within a list are AND-ed, alternatives for a resource are OR-ed, and each tagged resource must have a matching list. Tags must resolve within the same mapped endpoint and origin. Failed conditions return 412; missing required positive lock tokens return 423. Creation/deletion checks parent collection membership locks, and recursive operations check descendant locks. COPY checks destination locks without requiring source locks; MOVE checks both sides. One matching token per shared lock root suffices. Successful DELETE and MOVE remove source-rooted locks; MOVE does not transfer them to the destination. Successful overwrites remove destination-rooted locks. Custom handlers must perform their own checks (or use `WebDAVLockValidator.ValidateAsync`). Locks are not authorization: protect endpoints with normal authentication and authorization independently.

**These locks are deliberately best effort.** The cache stores one expiring registry per namespace to find inherited and descendant locks. A process-local semaphore serializes LOCK/UNLOCK updates in one server, but `IDistributedCache` has no atomic compare-and-set or transactions. Concurrent updates on different servers can overwrite each other, lose unrelated locks, or grant competing locks. Cache eviction, reset or data loss also loses locks. Do not use a very large lock namespace with this whole-registry approach. Write checks are not atomic with the subsequent filesystem operation; expiry, concurrent requests or partial failures can change state between them. SMB and other direct filesystem access bypass these locks entirely. Stronger guarantees require a backend-specific atomic lock store and coordinated file operations, not merely a SQL-backed `IDistributedCache`.

Without class-2 support or lock scopes, lockdiscovery is empty. Custom `AddClass2Support<TLockHandler, TUnlockHandler>()` registrations do not install this cache-backed store or enforce locks; register a corresponding `IWebDAVLockDiscovery` and enforce writes yourself. If class 2 or lock scopes are configured without a discovery provider, lock state is unavailable and an explicit request receives 404.

PUT streams the request body to a writable mount, returning 201 when creating a file and 204 when replacing one. It returns 405 for a collection, 409 for a missing or non-directory parent, 403 for a read-only mount, 400 for Content-Range or malformed entity tags, and 415 for Content-Encoding. If-Match and If-None-Match support `*`; when a target exists, specific entity tags are rejected with 501 because the default PUT handler does not evaluate them. If-Unmodified-Since is evaluated against the provider's last-modified time when If-Match is absent; invalid dates are ignored. WebDAV `If` is evaluated when class-2 support is enabled and rejected with 501 otherwise. Content-Type is not persisted; GET infers it from the file name. PUT writes directly to the provider stream: an interrupted or failed write can leave a partial file, and existence and precondition checks are not atomic against concurrent writers. Use a custom handler and provider when atomic replacement, metadata persistence, or stronger concurrency guarantees than best-effort locking are required.

COPY and MOVE accept same-origin absolute Destination URLs within the mapped endpoint; they reject overlapping source and destination paths. COPY supports Depth 0 and infinity; MOVE requires infinity. A new destination returns 201, an existing destination returns 204, and `Overwrite: F` rejects an existing destination with 412. Overwriting merges collections and replaces matching files while retaining destination-only children. This is intentionally different from RFC 4918 collection replacement semantics. File/directory type conflicts return 409. DELETE removes a resource recursively. The root and mount points cannot themselves be deleted, but recursive DELETE or MOVE can delete their children before failing on a mount point. DELETE, COPY and MOVE reject conditional headers they cannot evaluate with 501, and reject nonempty request bodies with 415. These operations are not transactional: a failure or cancellation can leave partially copied or deleted trees; MOVE copies before deleting its source. Failures are returned as a single error rather than per-resource 207 Multi-Status responses. They do not preserve resource metadata. With class-2 support enabled, they enforce cached locks as described above. Use custom handlers and providers when transactional or full WebDAV semantics are required.

Handlers are scoped and registered with `TryAddScoped`, so calling `AddWebDAVServer` repeatedly does not duplicate registrations or overwrite custom handlers registered beforehand. To replace one handler, implement its interface and register it before `AddWebDAVServer`, for example `builder.Services.AddScoped<IGetHandler, MyGetHandler>()` (with the handlers namespace imported). Each handler can inject scoped dependencies such as `WebDAVFileProvider`.

## Normalized endpoint paths

`WebDAVPath` in `JGUZDV.WebDAVServer.AspNetCore` binds directly to minimal API catch-all route parameters:

```csharp
app.MapGet("/dav/{**path}", (WebDAVPath? path) => path?.Value ?? string.Empty);
```

All Class 1 and Class 2 handlers use this type. `Value` (also returned by `ToString()`) is a decoded, root-relative path without leading or trailing slashes. Empty and `.` segments are removed, and `..` removes the preceding segment. For example, `/docs//draft/../hello%20world.txt` becomes `docs/hello world.txt`. A literal `+` remains `+`. An empty parsed path and the default struct value both represent the root. Minimal APIs bind an absent root catch-all value as null without calling `TryParse`, so custom endpoints using a catch-all without a route default should use a nullable parameter as shown above. The built-in endpoints instead use a `/` route default, which binds to the root and allows a non-nullable parameter.

Binding uses the standard static `TryParse` method on the route value, with no dependency on `RawTarget`, routing prefixes, or server features. Normalization URL-decodes its input, including `%2F` into `/`, before resolving segments. ASP.NET Core may already have decoded parts of that value, so double-encoded input can be decoded again (for example, `%252F` can become `/`). This trade-off is intentional; percent-encoded literals may also fail escape validation after ASP.NET Core decoding.

Paths traversing above the root, malformed percent escapes, backslashes, and control characters are rejected with HTTP 400 when parsing fails. Outside HTTP binding, use `WebDAVPath.Parse(urlEncodedPath)` or `WebDAVPath.TryParse`; `Parse` throws `ArgumentException` for invalid paths, while `TryParse` returns false. Pass a handler's `path.Value` to file providers without decoding it again. File-provider configuration paths retain their existing strict validation.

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

Physical paths must be absolute, and the directories must exist when their mounts are first used. Construct a separate provider for each user when the home directory depends on the authenticated user; do not share a user's provider with other users. `Mount` accepts a factory that creates a provider, optionally using the build's service provider. Each factory result is owned by the mounted tree, so create a new provider rather than returning a DI-owned instance. To compose nested mount points, mount another `MountedFileProvider`, for example `builder.Mount("/groups", () => new FileProviderBuilder().MountPhysicalDirectory("/team", teamPath).Build())`.

Register a scoped provider with DI and configure its mounts fluently:

```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddWebDAVServer()
    .AddFileProvider(files =>
    {
        files.MountPhysicalDirectory("/archive", archivePath)
            .MountWritablePhysicalDirectory("/home", userHomePath);
    });
```

`AddFileProvider` invokes the configuration action immediately with a `FileProviderBuilder` and returns the same `WebDAVServerBuilder`, so other capabilities such as `AddClass2Support` can be chained afterward. Mount factories remain lazy and receive the current scope's service provider.

Inject `WebDAVFileProvider` from the appropriate scope for both reads and writes. `IWritableFileProvider` is not registered separately, and these registrations do not replace the general `IFileProvider` service. Each scope builds its own tree on first resolution and disposes it at the end of the scope. Register the provider only once per service collection through `WebDAVServerBuilder.AddFileProvider`. Provider registration directly on `IServiceCollection` is no longer available.

Alternatively, call `Build(serviceProvider)` on a builder to create a tree manually. Each mount factory runs when its mount is first used, and a successfully created provider is reused for that tree. Factories receive the service provider passed to `Build`; keep its scope alive while the mounted provider is used. All factory results are owned and disposed by the mounted provider, so factories must return providers created for this tree rather than DI-owned instances. `Build()` works for physical mounts; a factory that requires services fails explicitly when first used unless `Build(serviceProvider)` was used.

Virtual paths use `/`, may have leading or trailing slashes, and are case-sensitive. Dot segments, backslashes, and empty interior segments are rejected. A mount path must be `/` or a single root-level name; a root mount cannot be combined with other mounts. Mounting another `MountedFileProvider` creates nested trees, but does not overlay mounts on a backing provider. Mount an empty provider if an empty virtual subtree is required. Each `Build` takes a snapshot of the configuration. Dispose the built provider to release every mount provider it has created.

`IWritableFileProvider.CreateDirectory` supports MKCOL. Mounted and impersonating providers forward the operation, and read-only mounts reject it. The physical implementation resolves paths through the physical file provider, checks that the target is absent and its parent exists, then calls `Directory.CreateDirectory`. Those checks and creation are not atomic: concurrent external filesystem changes can cause duplicate success or recreate a removed parent. Applications requiring atomic exclusive creation or stronger filesystem isolation should supply a custom writable provider.

`IWritableFileProvider.Delete` deletes a file or an empty directory, never recursively. Mount points and virtual directories cannot be deleted. Recursive WebDAV deletion enumerates collections and deletes their children before the collection itself, including children of mount points it later fails to delete. It does not guard against filesystem links or reparse points: a mounted tree containing them may lead deletion outside the intended directory or cause traversal cycles. Only mount trees where those entries are trusted or controlled. Impersonated providers execute deletion under their token.

`Watch` conservatively watches every mounted provider and may signal for changes outside the requested filter. Change notifications depend on the mounted providers. `IWritableFileProvider` exposes `CreateWriteStream` for file creation/replacement. `MountedFileProvider` routes that operation only to writable mounts; read-only mounts and virtual directories reject writes. `MountWritablePhysicalDirectory` creates or replaces files under its existing physical directory. Created physical providers are owned by the mounted provider and disposed with it. Provider registration does not implement access control or per-user resolution.

## Windows impersonation

On Windows, wrap a mount with `WindowsImpersonatingFileProvider` to run provider creation, file information and directory enumeration, and stream operations under an existing Windows access token:

```csharp
using JGUZDV.WebDAVServer.FileProviders;
using Microsoft.Win32.SafeHandles;

// Obtain a suitable token from a trusted authentication mechanism; keep it alive
// for the lifetime of the mounted provider and all returned streams/enumerators.
SafeAccessTokenHandle userToken = GetUserToken();
using var files = new FileProviderBuilder()
    .Mount("/home", () => new WindowsImpersonatingFileProvider(
        userToken, () => new WritablePhysicalFileProvider(userHomePath),
        loggerFactory.CreateLogger<WindowsImpersonatingFileProvider>()))
    .Build();
```

The caller owns the token; the decorator owns and disposes the provider created by its factory. Dispose streams and enumerators before disposing the token, and do not use returned objects after disposing the decorator. Do not share a user's token or mounted tree between users. The token must have impersonation rights and the access required by the underlying provider; errors propagate to the caller. The decorator does not authenticate users or obtain credentials.

`Watch` is invoked under impersonation, but the returned change token and its callbacks are controlled by the underlying provider and are not an impersonation boundary. Similarly, `PhysicalPath` is just a path: opening it directly bypasses the decorator. Use `CreateReadStream` and `CreateWriteStream` for impersonated file access.
