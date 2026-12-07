namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for OPTIONS.</summary>
public sealed class OptionsHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    /// <summary>Binds OPTIONS headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed OPTIONS headers.</returns>
    public static ValueTask<OptionsHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new OptionsHeaders(context.Request));
}
