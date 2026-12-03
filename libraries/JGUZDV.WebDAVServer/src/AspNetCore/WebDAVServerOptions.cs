namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Describes the capabilities configured for the WebDAV server.</summary>
public sealed class WebDAVServerOptions
{
    /// <summary>Gets or sets whether WebDAV class 2 support is enabled.</summary>
    public bool SupportsClass2 { get; set; }

    /// <summary>Write-lock scopes actually supported by the configured lock implementation.</summary>
    public IList<WebDAVLockScope> SupportedLocks { get; } = new List<WebDAVLockScope>();

    private int _entityTagPrefixBytes = 4096;

    /// <summary>Maximum number of file bytes included in generated weak entity tags. Zero uses metadata only.</summary>
    public int EntityTagPrefixBytes
    {
        get => _entityTagPrefixBytes;
        set => _entityTagPrefixBytes = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
}
