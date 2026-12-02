namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for MOVE.</summary>
public sealed class MoveHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    public static ValueTask<MoveHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MoveHeaders(context.Request));
}
