namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for DELETE.</summary>
public sealed class DeleteHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<DeleteHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new DeleteHeaders(context.Request));
}
