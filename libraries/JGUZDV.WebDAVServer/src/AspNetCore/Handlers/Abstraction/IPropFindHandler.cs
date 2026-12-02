using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV PROPFIND requests; an empty request body is represented by null.</summary>
public interface IPropFindHandler
{
    /// <summary>Returns properties for the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="request">The optional property selection body.</param>
    /// <param name="headers">The parsed PROPFIND request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the PROPFIND request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken cancellationToken);
}
