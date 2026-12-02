namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for PROPPATCH.</summary>
public sealed class PropPatchHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<PropPatchHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropPatchHeaders(context.Request));
}
