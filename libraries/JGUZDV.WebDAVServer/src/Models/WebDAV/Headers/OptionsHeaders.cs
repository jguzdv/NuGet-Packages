namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for OPTIONS.</summary>
public sealed class OptionsHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<OptionsHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new OptionsHeaders(context.Request));
}
