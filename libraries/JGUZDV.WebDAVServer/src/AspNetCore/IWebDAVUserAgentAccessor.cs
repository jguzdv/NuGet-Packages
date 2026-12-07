namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Classifies the current request's user agent for WebDAV interoperability.</summary>
public interface IWebDAVUserAgentAccessor
{
    /// <summary>Whether the current request appears to originate from a Microsoft WebDAV client.</summary>
    bool IsMicrosoft { get; }
}

/// <summary>Classifies common Microsoft WebDAV user agents.</summary>
public sealed class WebDAVUserAgentAccessor(IHttpContextAccessor contextAccessor) : IWebDAVUserAgentAccessor
{
    /// <inheritdoc />
    public bool IsMicrosoft
    {
        get
        {
            var userAgent = contextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
            return userAgent is not null &&
                (userAgent.Contains("Microsoft-WebDAV-MiniRedir", StringComparison.OrdinalIgnoreCase) ||
                 userAgent.Contains("Microsoft Office", StringComparison.OrdinalIgnoreCase) ||
                 userAgent.Contains("Microsoft Data Access Internet Publishing Provider", StringComparison.OrdinalIgnoreCase));
        }
    }
}
