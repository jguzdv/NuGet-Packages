namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Describes the capabilities configured for the WebDAV server.</summary>
public sealed class WebDAVServerOptions
{
    /// <summary>Gets or sets whether WebDAV class 2 support is enabled.</summary>
    public bool SupportsClass2 { get; set; }

    /// <summary>Write-lock scopes actually supported by the configured lock implementation.</summary>
    public IList<WebDAVLockScope> SupportedLocks { get; } = new List<WebDAVLockScope>();

    /// <summary>Shared cache key for one logical WebDAV namespace. All replicas must use the same value.</summary>
    public string LockCacheKey { get; set; } = "JGUZDV.WebDAVServer:Locks:v1";

    /// <summary>Maximum and default lock lifetime. Infinite requests are limited to this value.</summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Whether lock paths distinguish case. Defaults to false for SMB/Windows shares.</summary>
    public bool LockPathsCaseSensitive { get; set; }

    private int _entityTagPrefixBytes = 4096;

    /// <summary>Maximum number of file bytes included in generated weak entity tags. Zero uses metadata only.</summary>
    public int EntityTagPrefixBytes
    {
        get => _entityTagPrefixBytes;
        set => _entityTagPrefixBytes = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }
}
