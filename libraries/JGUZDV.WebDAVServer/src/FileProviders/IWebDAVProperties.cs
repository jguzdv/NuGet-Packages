using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Optional WebDAV properties supplied by an <see cref="IFileInfo"/>.</summary>
public interface IWebDAVProperties
{
    /// <summary>A persisted resource creation time, or null if unavailable.</summary>
    DateTimeOffset? CreationDate { get; }

    /// <summary>The resource's last access time, or null if unavailable.</summary>
    DateTimeOffset? LastAccessTime { get; }

    /// <summary>The resource's last write time, or null if unavailable.</summary>
    DateTimeOffset? LastWriteTime { get; }

    /// <summary>The resource's file attributes, or null if unavailable.</summary>
    FileAttributes? Attributes { get; }
}
