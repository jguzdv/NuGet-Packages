namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Describes the capabilities configured for the WebDAV server.</summary>
public sealed class WebDAVServerOptions
{
    /// <summary>Gets or sets whether WebDAV class 2 support is enabled.</summary>
    public bool SupportsClass2 { get; set; }
}
