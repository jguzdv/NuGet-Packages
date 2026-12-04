using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Creates WebDAV XML error responses.</summary>
public static class WebDAVErrorResult
{
    /// <summary>Creates an error response with the given WebDAV error model and HTTP status.</summary>
    public static IResult Create(Error error, int statusCode) => WebDAVXml.Result(error, statusCode);

    /// <summary>Creates the forbidden response for an unsupported infinite-depth PROPFIND.</summary>
    public static IResult PropFindFiniteDepth() => Create(new Error
    {
        Items = [new object()],
        ItemsElementName = [ErrorChoice.PropFindFiniteDepth]
    }, StatusCodes.Status403Forbidden);
}
