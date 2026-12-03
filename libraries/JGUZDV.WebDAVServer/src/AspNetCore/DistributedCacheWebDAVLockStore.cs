using System.Globalization;
using System.Text.Json;
using System.Xml;

using JGUZDV.WebDAVServer.Models.WebDAV;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Stores best-effort WebDAV locks in a shared cache. Updates are serialized locally, not across servers.</summary>
public sealed class DistributedCacheWebDAVLockStore(IDistributedCache cache, IOptions<WebDAVServerOptions> options, TimeProvider timeProvider) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    internal DateTimeOffset UtcNow => timeProvider.GetUtcNow();
    internal StringComparison PathComparison => options.Value.LockPathsCaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    internal bool SamePath(string first, string second) => string.Equals(first, second, PathComparison);
    internal bool IsDescendant(string path, string parent) => parent.Length == 0 ? path.Length > 0 : path.StartsWith(parent + "/", PathComparison);
    internal bool Applies(StoredWebDAVLock item, string path) => SamePath(item.Path, path) || (item.InfiniteDepth && IsDescendant(path, item.Path));

    internal async Task<List<StoredWebDAVLock>> ReadAsync(CancellationToken cancellationToken)
    {
        var bytes = await cache.GetAsync(options.Value.LockCacheKey, cancellationToken);
        var locks = bytes is null ? [] : JsonSerializer.Deserialize<List<StoredWebDAVLock>>(bytes)
            ?? throw new InvalidDataException("The WebDAV lock cache contains null lock state.");
        locks.RemoveAll(item => item.ExpiresAt <= UtcNow);
        if (locks.Any(item => item.Path is null || !item.Path.StartsWith("physical:", StringComparison.Ordinal)))
        {
            throw new InvalidDataException("The WebDAV lock cache contains legacy logical-path locks. Wait for them to expire or clear the cache before enabling physical-path locking.");
        }
        return locks;
    }

    internal async Task<T> UpdateAsync<T>(Func<List<StoredWebDAVLock>, Task<T>> update, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var locks = await ReadAsync(cancellationToken);
            var original = locks.ToArray();
            var result = await update(locks);
            if (locks.SequenceEqual(original))
            {
                return result;
            }
            if (locks.Count == 0)
            {
                await cache.RemoveAsync(options.Value.LockCacheKey, cancellationToken);
            }
            else
            {
                await cache.SetAsync(options.Value.LockCacheKey, JsonSerializer.SerializeToUtf8Bytes(locks),
                    new DistributedCacheEntryOptions { AbsoluteExpiration = locks.Max(item => item.ExpiresAt) }, cancellationToken);
            }
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    internal Task RemoveRootedLocksAsync(string path, CancellationToken cancellationToken) => UpdateAsync(locks =>
    {
        locks.RemoveAll(item => SamePath(item.Path, path) || IsDescendant(item.Path, path));
        return Task.FromResult(true);
    }, cancellationToken);

    internal ActiveLock ToActiveLock(StoredWebDAVLock item)
    {
        XmlElement? owner = null;
        if (item.OwnerXml is not null)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(item.OwnerXml);
            owner = document.DocumentElement;
        }
        return new ActiveLock
        {
            LockScope = new LockScope { Item = new object(), ItemElementName = item.Shared ? LockScopeChoice.Shared : LockScopeChoice.Exclusive },
            LockType = new LockType { Item = new object() },
            Depth = item.InfiniteDepth ? ActiveLockDepth.Infinity : ActiveLockDepth.Item0,
            Owner = owner,
            Timeout = "Second-" + Math.Max(1, (long)Math.Ceiling((item.ExpiresAt - UtcNow).TotalSeconds)).ToString(CultureInfo.InvariantCulture),
            LockToken = new LockToken { Href = item.Token },
            LockRoot = new LockRoot { Href = item.Href }
        };
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();
}

internal sealed record StoredWebDAVLock(string Path, string Href, string Token, bool Shared, bool InfiniteDepth, string? OwnerXml, DateTimeOffset ExpiresAt);
