namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for UNLOCK.</summary>
public sealed class UnlockHeaders : ConditionalRequestHeaders
{
    /// <summary>Initializes UNLOCK headers from an HTTP request.</summary>
    /// <param name="request">The request whose headers are read.</param>
    public UnlockHeaders(HttpRequest request) : base(request)
    {
        if (request.Headers.TryGetValue("Lock-Token", out var values))
        {
            var value = values.ToString();
            if (value.Length < 3 || value[0] != '<' || value[^1] != '>' ||
                !Uri.IsWellFormedUriString(value[1..^1], UriKind.Absolute) ||
                !Uri.TryCreate(value[1..^1], UriKind.Absolute, out var token))
            {
                throw new BadHttpRequestException("Invalid Lock-Token header.");
            }

            LockToken = token;
        }
    }

    /// <summary>Gets the parsed lock token URI, if present.</summary>
    public Uri? LockToken { get; }
    /// <summary>Binds UNLOCK headers from the current HTTP context.</summary>
    /// <param name="context">The HTTP context containing the request.</param>
    /// <returns>The parsed UNLOCK headers.</returns>
    public static ValueTask<UnlockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new UnlockHeaders(context.Request));
}
