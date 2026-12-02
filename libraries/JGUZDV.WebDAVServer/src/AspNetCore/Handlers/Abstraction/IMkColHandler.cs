using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV MKCOL requests.</summary>
public interface IMkColHandler
{
    /// <summary>Creates a collection at the specified path.</summary>
    /// <param name="path">The decoded collection path.</param>
    /// <param name="body">The request body.</param>
    /// <param name="headers">The parsed MKCOL request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the MKCOL request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, MkColHeaders headers, CancellationToken cancellationToken);
}
