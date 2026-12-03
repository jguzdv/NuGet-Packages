using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore;

internal sealed class WebDAVLockDiscovery(DistributedCacheWebDAVLockStore store, WebDAVFileProvider provider) : IWebDAVLockDiscovery
{
    public async Task<IReadOnlyList<ActiveLock>?> GetActiveLocksAsync(string path, CancellationToken cancellationToken = default)
    {
        var identity = provider.GetLockIdentity(path);
        if (identity is null)
        {
            return null;
        }
        return (await store.ReadAsync(cancellationToken)).Where(item => store.Applies(item, identity)).Select(store.ToActiveLock).ToArray();
    }
}
