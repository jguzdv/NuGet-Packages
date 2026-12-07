using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Releases cached WebDAV locks using their root URI and token.</summary>
public sealed class UnlockHandler(DistributedCacheWebDAVLockStore store, WebDAVLockValidator validator, WebDAVFileProvider provider) : IUnlockHandler
{
    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, UnlockHeaders headers, CancellationToken cancellationToken)
    {
        if (headers.LockToken is null)
        {
            return Task.FromResult<IResult>(Results.BadRequest());
        }
        if (headers.IfMatch.Count > 0 || headers.IfNoneMatch.Count > 0 || headers.IfUnmodifiedSince.Count > 0)
        {
            return Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));
        }
        var identity = provider.GetLockIdentity(path.Value);
        if (identity is null)
        {
            return Task.FromResult<IResult>(Results.StatusCode(StatusCodes.Status501NotImplemented));
        }
        return store.UpdateAsync<IResult>(async locks =>
        {
            if (await validator.EvaluateIfAsync(locks, path, headers, cancellationToken) is null)
            {
                return Results.StatusCode(StatusCodes.Status412PreconditionFailed);
            }
            var removed = locks.RemoveAll(item => store.SamePath(item.Path, identity) && item.Token == headers.LockToken.AbsoluteUri);
            return removed > 0 ? Results.NoContent() : WebDAVErrorResult.Create(new Error
            {
                Items = [new object()],
                ItemsElementName = [ErrorChoice.LockTokenMatchesRequestUri]
            }, StatusCodes.Status409Conflict);
        }, cancellationToken);
    }
}
