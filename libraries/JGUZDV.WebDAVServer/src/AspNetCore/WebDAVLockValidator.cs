using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Evaluates WebDAV If conditions and checks cached locks before default write operations.</summary>
public sealed class WebDAVLockValidator(DistributedCacheWebDAVLockStore store, WebDAVFileProvider provider, IEntityTagGenerator entityTags, ILogger<WebDAVLockValidator> logger)
{
    /// <summary>Returns a failed precondition or locked response, or null when the operation may proceed.</summary>
    /// <param name="path">The request resource.</param>
    /// <param name="headers">The parsed conditional headers.</param>
    /// <param name="cancellationToken">Cancels cache and entity-tag reads.</param>
    /// <param name="recursive">Whether the source tree and its parent membership are modified.</param>
    /// <param name="destination">An optional destination tree whose locks must also be submitted.</param>
    /// <param name="protectSource">Whether source locks are required. False for COPY or read-only condition checks.</param>
    public async Task<IResult?> ValidateAsync(WebDAVPath path, ConditionalRequestHeaders headers, CancellationToken cancellationToken,
        bool recursive = false, WebDAVPath? destination = null, bool protectSource = true)
    {
        var locks = await store.ReadAsync(cancellationToken);
        var submitted = await EvaluateIfAsync(locks, path, headers, cancellationToken);
        if (submitted is null)
        {
            LogMessages.LockConditionFailed(logger, path.Value);
            return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
        }

        var affected = new List<(string Path, bool Recursive)>();
        bool Add(WebDAVPath resource, bool descendants)
        {
            var identity = provider.GetLockIdentity(resource.Value);
            if (identity is null)
            {
                return false;
            }
            affected.Add((identity, descendants));
            return true;
        }
        bool AddParent(WebDAVPath resource, WebDAVPath parent)
        {
            var identity = provider.GetLockIdentity(parent.Value);
            if (identity is null)
            {
                var childIdentity = provider.GetLockIdentity(resource.Value);
                var separator = childIdentity?.LastIndexOf('/') ?? -1;
                if (separator < 0)
                {
                    return false;
                }

                identity = childIdentity![..separator];
            }
            affected.Add((identity, false));
            return true;
        }
        if (protectSource)
        {
            if (!Add(path, recursive))
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }

            if ((recursive || !provider.GetFileInfo(path.Value).Exists) && path.Parent is { } parent && !AddParent(path, parent))
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }
        }
        if (destination is { } target)
        {
            if (!Add(target, true))
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }

            if (target.Parent is { } parent && !AddParent(target, parent))
            {
                return Results.StatusCode(StatusCodes.Status501NotImplemented);
            }
        }

        var required = locks.Where(item => affected.Any(target => store.Applies(item, target.Path) ||
            (target.Recursive && store.IsDescendant(item.Path, target.Path))));
        foreach (var group in required.GroupBy(item => item.Path, StringComparerFromStore()))
        {
            if (!group.Any(item => submitted.Contains(item.Token)))
            {
                LogMessages.RequiredLockNotSubmitted(logger, path.Value);
                return Results.StatusCode(StatusCodes.Status423Locked);
            }
        }
        return null;
    }

    private StringComparer StringComparerFromStore() => store.PathComparison == StringComparison.Ordinal ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    internal async Task<HashSet<string>?> EvaluateIfAsync(IReadOnlyList<StoredWebDAVLock> locks, WebDAVPath requestPath,
        ConditionalRequestHeaders headers, CancellationToken cancellationToken)
    {
        var submitted = new HashSet<string>(StringComparer.Ordinal);
        if (headers.If is null)
        {
            return submitted;
        }

        foreach (var group in headers.If.Lists.GroupBy(list => list.ResourceTag?.OriginalString))
        {
            var resource = group.First().ResourceTag;
            var path = resource is null ? requestPath : headers.ResolveResourceTag(resource);
            if (path is null)
            {
                return null;
            }

            var matched = false;
            var identity = provider.GetLockIdentity(path.Value.Value);
            string? entityTag = null;
            if (group.Any(list => list.Conditions.Any(condition => condition.ETag is not null)))
            {
                var info = provider.GetFileInfo(path.Value.Value);
                entityTag = info.Exists ? await entityTags.GetEntityTagAsync(info, cancellationToken) : null;
            }
            foreach (var list in group)
            {
                var valid = list.Conditions.All(condition =>
                {
                    var match = condition.StateToken is { } token
                        ? identity is not null && locks.Any(item => item.Token == token.AbsoluteUri && store.Applies(item, identity))
                        : entityTag is not null && WeakTag(entityTag) == condition.ETag!.Tag;
                    return condition.Not ? !match : match;
                });
                if (!valid)
                {
                    continue;
                }
                matched = true;
                foreach (var condition in list.Conditions.Where(condition => !condition.Not && condition.StateToken is not null))
                {
                    submitted.Add(condition.StateToken!.AbsoluteUri);
                }
            }
            if (!matched)
            {
                return null;
            }
        }
        return submitted;
    }

    private static string WeakTag(string value) => value.StartsWith("W/", StringComparison.Ordinal) ? value[2..] : value;
}
