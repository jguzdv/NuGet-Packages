using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV GET requests.</summary>
public interface IGetHandler
{
    /// <summary>Returns the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed GET request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the GET request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, GetHeaders headers, CancellationToken cancellationToken);
}
