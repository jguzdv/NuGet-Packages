using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Moves resources through the configured provider.</summary>
public sealed class MoveHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null, DistributedCacheWebDAVLockStore? lockStore = null) : IMoveHandler
{
    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, Stream body, MoveHeaders headers, CancellationToken cancellationToken)
        => TransferHandler.HandleAsync(provider, path, body, headers, TransferType.Move, cancellationToken, locks, lockStore);
}
