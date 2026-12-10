using System.Xml;
using System.Xml.Serialization;

using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;
using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Creates and refreshes best-effort cached WebDAV write locks.</summary>
public sealed class LockHandler(DistributedCacheWebDAVLockStore store, WebDAVLockValidator validator,
    WebDAVFileProvider provider, IOptions<WebDAVServerOptions> options, ILogger<LockHandler> logger) : ILockHandler
{
    private static readonly XmlSerializer Serializer = new(typeof(ActiveLock), new XmlRootAttribute("activelock") { Namespace = "DAV:" });

    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, LockInfo? request, LockHeaders headers, CancellationToken cancellationToken)
    {
        if (headers.Depth == DepthHeader.One)
        {
            return Task.FromResult<IResult>(Results.BadRequest());
        }
        if (!HeaderParsing.ValidEntityTags(headers.IfMatch) || !HeaderParsing.ValidEntityTags(headers.IfNoneMatch))
        {
            return Task.FromResult<IResult>(Results.BadRequest());
        }
        if (headers.IfMatch.Count > 0 || headers.IfNoneMatch.Count > 0 || headers.IfUnmodifiedSince.Count > 0)
        {
            return Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));
        }
        if (request is not null && (request.LockType?.Item is null || request.LockScope?.Item is null ||
            request.LockScope.ItemElementName is not (LockScopeChoice.Exclusive or LockScopeChoice.Shared)))
        {
            return Task.FromResult<IResult>(Results.BadRequest());
        }

        var identity = provider.GetLockIdentity(path.Value);
        if (identity is null)
        {
            return Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));
        }

        return store.UpdateAsync<IResult>(async locks =>
        {
            var submitted = await validator.EvaluateIfAsync(locks, path, headers, cancellationToken);
            if (submitted is null)
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }
            var lifetime = options.Value.LockTimeout;
            foreach (var preference in headers.Timeout?.Values ?? [])
            {
                if (preference.IsInfinite)
                {
                    break;
                }

                if (preference.Duration is { } duration && duration > TimeSpan.Zero)
                {
                    lifetime = duration < lifetime ? duration : lifetime;
                    break;
                }
            }
            if (request is null)
            {
                var matching = locks.Where(item => store.SamePath(item.Path, identity) && submitted.Contains(item.Token)).ToArray();
                if (matching.Length != 1)
                {
                    return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
                }
                var refreshed = matching[0] with { ExpiresAt = store.UtcNow + lifetime };
                locks[locks.IndexOf(matching[0])] = refreshed;
                return Response(refreshed, StatusCodes.Status200OK, false);
            }

            var shared = request.LockScope!.ItemElementName == LockScopeChoice.Shared;
            var scope = shared ? WebDAVLockScope.Shared : WebDAVLockScope.Exclusive;
            if (!options.Value.SupportedLocks.Contains(scope))
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }
            var infinite = headers.Depth != DepthHeader.Zero;
            var conflicting = locks.Where(item => (store.Applies(item, identity) ||
                (infinite && store.IsDescendant(item.Path, identity))) && (!shared || !item.Shared)).ToArray();
            if (conflicting.Length > 0)
            {
                LogMessages.ConflictingLock(logger, path.Value, conflicting.Length);
                return WebDAVErrorResult.Create(new Error
                {
                    Items = [new ErrorNoConflictingLock { Hrefs = conflicting.Select(item => item.Href).Distinct().ToArray() }],
                    ItemsElementName = [ErrorChoice.NoConflictingLock]
                }, StatusCodes.Status423Locked);
            }

            var exists = provider.GetFileInfo(path.Value).Exists || ResourceOperations.IsCollection(provider, path.Value);
            if (!exists)
            {
                if (!provider.GetDirectoryContents(path.Parent?.Value ?? string.Empty).Exists)
                {
                    return Results.Conflict();
                }
                var validation = await validator.ValidateAsync(path, headers, cancellationToken);
                if (validation is not null)
                {
                    return validation;
                }

                try
                {
                    await using var stream = provider.CreateWriteStream(path.Value, FileMode.CreateNew);
                }
                catch (NotSupportedException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
                catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
                catch (DirectoryNotFoundException) { return Results.Conflict(); }
                catch (IOException) when (provider.GetFileInfo(path.Value).Exists) { return Results.Conflict(); }
            }

            var item = new StoredWebDAVLock(identity, headers.ResourceHref, "opaquelocktoken:" + Guid.NewGuid(),
                shared, infinite, request.Owner?.OuterXml, store.UtcNow + lifetime);
            locks.Add(item);
            return Response(item, exists ? StatusCodes.Status200OK : StatusCodes.Status201Created, true);
        }, cancellationToken);
    }

    private IResult Response(StoredWebDAVLock item, int statusCode, bool includeToken)
    {
        var document = new XmlDocument();
        var discovery = document.CreateElement("lockdiscovery", "DAV:");
        var active = new XmlDocument();
        using (var writer = active.CreateNavigator()!.AppendChild())
        {
            Serializer.Serialize(writer, store.ToActiveLock(item));
        }
        discovery.AppendChild(document.ImportNode(active.DocumentElement!, true));
        return new LockResult(WebDAVXml.Result(new Prop { Any = [discovery] }, statusCode), includeToken ? item.Token : null);
    }

    private sealed class LockResult(IResult inner, string? token) : IResult
    {
        public Task ExecuteAsync(HttpContext context)
        {
            if (token is not null)
            {
                context.Response.Headers["Lock-Token"] = "<" + token + ">";
            }

            return inner.ExecuteAsync(context);
        }
    }
}
