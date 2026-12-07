using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Generates an HTTP entity tag for a resource.</summary>
public interface IEntityTagGenerator
{
    /// <summary>Returns a quoted HTTP entity tag, or null when no tag is available.</summary>
    /// <param name="file">The resource to describe.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    Task<string?> GetEntityTagAsync(IFileInfo file, CancellationToken cancellationToken = default);
}
