using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Supplies active locks for a resource, including inherited locks.</summary>
public interface IWebDAVLockDiscovery
{
    /// <summary>Returns active locks for a decoded, root-relative path, or null when lock state is unavailable.</summary>
    Task<IReadOnlyList<ActiveLock>?> GetActiveLocksAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>Defines a lock type advertised in DAV:supportedlock.</summary>
public enum WebDAVLockScope
{
    /// <summary>An exclusive write lock.</summary>
    Exclusive,
    /// <summary>A shared write lock.</summary>
    Shared
}
