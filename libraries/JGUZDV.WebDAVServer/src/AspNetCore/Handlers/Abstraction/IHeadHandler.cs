using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV HEAD requests.</summary>
public interface IHeadHandler
{
    /// <summary>Returns the headers for the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed HEAD request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the HEAD request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, HeadHeaders headers, CancellationToken cancellationToken);
}
