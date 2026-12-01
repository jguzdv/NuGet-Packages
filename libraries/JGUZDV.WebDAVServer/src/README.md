# JGUZDV.WebDAVServer

## WebDAV XML models

`Models\WebDAV` contains the `XmlSerializer` models and `WebDAV.xsd`. The models were originally generated with Xsd.exe and have since been renamed and maintained by hand. Their XML serialization attributes preserve WebDAV element names; they do not themselves validate XML against the schema.

PROPFIND, PROPPATCH, and LOCK endpoints deserialize request bodies into `PropFind`, `PropertyUpdate`, and `LockInfo` respectively, and pass them to the corresponding handler. These types expose `BindAsync`, so they can also be used as parameters in custom minimal API endpoints. Declare the parameter nullable to accept an empty body as null, or non-nullable to reject it with 400. An empty PROPFIND body is passed as null (the handler should treat it as allprop); an empty LOCK body is passed as null for lock refresh. PROPPATCH requires a body. Existing custom implementations of these three handler interfaces must accept the new model argument.

Non-empty bodies must useNon-empty bodies must use `application/xml`, `text/xml`, or a `+xml` media type and are limited to 1 MiB. Malformed XML, an incorrect root element or namespace, a prohibited DTD, or a missing required body returns 400; unsupported media types or character sets return 415 and oversized bodies return 413. Invalid non-empty bodies cause `BindAsync` to throw `BadHttpRequestException` with the corresponding status; applications with exception-handling middleware should preserve that status. A byte-order mark takes precedence over the HTTP charset; without either, the XML declaration determines the encoding. `XmlSerializer` is not schema validation and can ignore unknown elements; handlers remain responsible for validating the request's WebDAV semantics, including choices and required properties.

A handler can return `WebDAVXml.Result(model, StatusCodes.Status207MultiStatus)` for an XML response. It serializes the model as UTF-8 `application/xml`; use the status appropriate to the operation. For example, return a `MultiStatus` for a 207 response or a `Prop` for a successful lock response. The result serializes the supplied model; it does not check whether that model is schema-valid.

## Request handlers and endpoints

Register the handlers before building the application, then map the desired WebDAV classes:

```csharp
using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using JGUZDV.WebDAVServer.FileProviders;

builder.Services.AddFileProviders().MountPhysicalDirectory("/archive", archivePath);
builder.Services.AddWebDAVServer();
var app = builder.Build();
app.MapClass1Endpoints("/dav");
app.MapClass2Endpoints("/dav");
```

Class 1 maps OPTIONS, MKCOL, GET, PUT, DELETE, PROPFIND, PROPPATCH, HEAD, COPY, and MOVE. Class 2 maps LOCK and UNLOCK; map both methods for Class 2 support. Each endpoint resolves its own interface from `JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction` (`IOptionsHandler`, `IMkColHandler`, `IGetHandler`, `IPutHandler`, `IDeleteHandler`, `IPropFindHandler`, `IPropPatchHandler`, `IHeadHandler`, `ICopyHandler`, `IMoveHandler`, `ILockHandler`, or `IUnlockHandler`). Its `HandleAsync` method receives the current `HttpContext`, nullable normalized `WebDAVPath`, a method-specific request headers object, and request cancellation token, and returns a `Task<IResult>`. The three XML request handlers also receive their deserialized model as described above. Existing custom handler implementations must add the appropriate headers argument.

Header models live in `JGUZDV.WebDAVServer.Models.WebDAV.Headers`; each provides `BindAsync` and can also be used in custom minimal API endpoints, for example `app.MapGet("/headers", (GetHeaders headers) => headers.Range.ToString())`. Common conditional headers are available on every model. `If` is parsed into tagged or untagged lists of state-token and entity-tag conditions; resource tags are not resolved against the request URI. COPY and MOVE expose Destination, Overwrite and Depth; LOCK exposes Depth and ordered Timeout preferences, including unrecognized extensions; UNLOCK exposes Lock-Token. PUT and MKCOL expose content metadata, and GET and HEAD expose Range and If-Range. Standard HTTP conditions, Range, Destination and content type are preserved as raw `StringValues`; their validation and interpretation remain the handler's responsibility. Missing optional WebDAV headers are null, except PROPFIND Depth, which defaults to infinity. Invalid If, Depth, Overwrite, Timeout or Lock-Token values are rejected with HTTP 400 during binding before the handler runs. Method-specific requirements and allowed Depth values must still be checked by the handler. Binding conditions does not evaluate them or enforce locks; custom handlers must do that themselves. The default GET and HEAD result uses ASP.NET Core's existing HTTP range and conditional response processing.

GET and HEAD use the same default handler implementation to serve files through `WebDAVFileProvider`; directories and missing paths return 404. PROPFIND supports depth 0 and 1, allprop, propname, and explicit properties for displayname, resourcetype, getlastmodified, getcontentlength, and getcontenttype. Unknown properties are reported in a 404 propstat. Infinite depth (including an omitted Depth header) is rejected with 403 and `DAV:propfind-finite-depth`. `DepthHeaderParser.TryParse` exposes the same parsing behavior for other consumers. MKCOL creates an empty collection in a writable mount and requires an existing parent. It returns 201 on creation, 405 for an existing target, 409 for a missing or non-directory parent, 403 for a read-only mount, and 415 for a non-empty body. On a missing target, If-Match fails with 412 and If-None-Match succeeds; malformed entity tags return 400. WebDAV `If` conditions cannot be evaluated because the default server has no lock manager, so MKCOL rejects them with 501 rather than ignoring them. MKCOL does not implement locking or extended MKCOL bodies. Register a provider using `AddFileProviders` before using these default handlers. The other default handlers remain 501 stubs, including COPY and MOVE; OPTIONS does not yet advertise DAV compliance. Path binding rejects invalid paths with HTTP 400 before invoking a handler.

Handlers are scoped and registered with `TryAddScoped`, so calling `AddWebDAVServer` repeatedly does not duplicate registrations or overwrite custom handlers registered beforehand. To replace one handler, implement its interface and register it before `AddWebDAVServer`, for example `builder.Services.AddScoped<IGetHandler, MyGetHandler>()` (with the handlers namespace imported). Each handler can inject scoped dependencies such as `WebDAVFileProvider`.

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

Inject `WebDAVFileProvider` from the appropriate scope for both reads and writes. `IWritableFileProvider` is not registered separately, and these registrations do not replace the general `IFileProvider` service. Each scope builds its own tree on first resolution and disposes it at the end of the scope. Call `AddFileProviders` only once per service collection, and finish configuring the returned builder before resolving services.

Alternatively, call `Build(serviceProvider)` on a builder to create a tree manually. Each mount factory runs when its mount is first used, and a successfully created provider is reused for that tree. Factories receive the service provider passed to `Build`; keep its scope alive while the mounted provider is used. All factory results are owned and disposed by the mounted provider, so factories must return providers created for this tree rather than DI-owned instances. `Build()` works for physical mounts; a factory that requires services fails explicitly when first used unless `Build(serviceProvider)` was used.

Virtual paths use `/`, may have leading or trailing slashes, and are case-sensitive. Dot segments, backslashes, and empty interior segments are rejected. Mounts and virtual directories take precedence over same-named backing entries; nested mounts take precedence over their parent mount. Each `Build` takes a snapshot of the configuration. Dispose the built provider to release every mount provider it has created.

`IWritableFileProvider.CreateDirectory` supports MKCOL. Mounted and impersonating providers forward the operation, and read-only mounts reject it. The physical implementation resolves paths through the physical file provider, checks that the target is absent and its parent exists, then calls `Directory.CreateDirectory`. Those checks and creation are not atomic: concurrent external filesystem changes can cause duplicate success or recreate a removed parent. Applications requiring atomic exclusive creation or stronger filesystem isolation should supply a custom writable provider.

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
        userToken, () => new WritablePhysicalFileProvider(userHomePath)))
    .Build();
```

The caller owns the token; the decorator owns and disposes the provider created by its factory. Dispose streams and enumerators before disposing the token, and do not use returned objects after disposing the decorator. Do not share a user's token or mounted tree between users. The token must have impersonation rights and the access required by the underlying provider; errors propagate to the caller. The decorator does not authenticate users or obtain credentials.

`Watch` is invoked under impersonation, but the returned change token and its callbacks are controlled by the underlying provider and are not an impersonation boundary. Similarly, `PhysicalPath` is just a path: opening it directly bypasses the decorator. Use `CreateReadStream` and `CreateWriteStream` for impersonated file access.
