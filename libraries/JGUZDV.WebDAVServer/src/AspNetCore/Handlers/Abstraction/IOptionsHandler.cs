using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV OPTIONS requests.</summary>
public interface IOptionsHandler
{
    /// <summary>Returns the capabilities available for the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed OPTIONS request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the OPTIONS request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, OptionsHeaders headers, CancellationToken cancellationToken);
}
