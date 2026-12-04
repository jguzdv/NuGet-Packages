using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PROPPATCH requests.</summary>
public interface IPropPatchHandler
{
    /// <summary>Updates properties on the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="request">The property update request body.</param>
    /// <param name="headers">The parsed PROPPATCH request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the PROPPATCH request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken cancellationToken);
}
