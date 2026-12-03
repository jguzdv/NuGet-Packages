using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Copies resources through the configured provider.</summary>
public sealed class CopyHandler(WebDAVFileProvider provider, WebDAVLockValidator? locks = null) : ICopyHandler
{
    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, Stream body, CopyHeaders headers, CancellationToken cancellationToken)
        => TransferHandler.HandleAsync(provider, path, body, headers, TransferType.Copy, cancellationToken, locks);
}
