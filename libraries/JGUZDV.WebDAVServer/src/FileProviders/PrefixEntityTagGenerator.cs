using System.Buffers.Binary;
using System.Security.Cryptography;

using JGUZDV.WebDAVServer.AspNetCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>Generates weak entity tags from metadata and a bounded file prefix.</summary>
public sealed class PrefixEntityTagGenerator(IOptions<WebDAVServerOptions> options) : IEntityTagGenerator
{
    /// <inheritdoc />
    public async Task<string?> GetEntityTagAsync(IFileInfo file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        cancellationToken.ThrowIfCancellationRequested();
        if (!file.Exists || file.IsDirectory || file.PhysicalPath is null)
        {
            return null;
        }

        await using var stream = file.CreateReadStream();
        if (!stream.CanSeek)
        {
            return null;
        }

        stream.Position = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var metadata = new byte[16];
        BinaryPrimitives.WriteInt64LittleEndian(metadata, file.Length);
        BinaryPrimitives.WriteInt64LittleEndian(metadata.AsSpan(8), file.LastModified.UtcTicks);
        hash.AppendData(metadata);
        var buffer = new byte[4096];
        var remaining = options.Value.EntityTagPrefixBytes;
        while (remaining > 0)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)), cancellationToken);
            if (count == 0)
            {
                break;
            }
            hash.AppendData(buffer.AsSpan(0, count));
            remaining -= count;
        }
        return "W/\"" + Convert.ToHexString(hash.GetHashAndReset()) + "\"";
    }
}
