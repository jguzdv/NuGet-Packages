namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Headers for UNLOCK.</summary>
public sealed class UnlockHeaders : ConditionalRequestHeaders
{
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

    public Uri? LockToken { get; }
    public static ValueTask<UnlockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new UnlockHeaders(context.Request));
}
