namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>
/// Creates or replaces files in a provider.
/// </summary>
public interface IWritableFileProvider
{
    /// <summary>
    /// Creates a stream that writes the specified relative file path.
    /// </summary>
    Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew);
}
