namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for MOVE.</summary>
public sealed class MoveHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    /// <summary>Binds MOVE headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed MOVE headers.</returns>
    public static ValueTask<MoveHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MoveHeaders(context.Request));
}
