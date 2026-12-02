using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;

/// <summary>Handles WebDAV COPY requests.</summary>
public interface ICopyHandler
{
    /// <summary>Copies the resource at the specified path to the destination in the request headers.</summary>
    /// <param name="path">The decoded source path.</param>
    /// <param name="body">The request body.</param>
    /// <param name="headers">The parsed COPY request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the COPY request.</returns>
    Task<IResult> HandleAsync(WebDAVPath path, Stream body, CopyHeaders headers, CancellationToken cancellationToken);
}
