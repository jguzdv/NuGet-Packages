namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PROPPATCH.</summary>
public sealed class PropPatchHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    /// <summary>Binds PROPPATCH headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed PROPPATCH headers.</returns>
    public static ValueTask<PropPatchHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropPatchHeaders(context.Request));
}
