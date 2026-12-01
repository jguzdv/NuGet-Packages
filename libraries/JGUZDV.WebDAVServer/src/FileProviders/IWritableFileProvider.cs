namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>
/// Creates files and directories in a provider.
/// </summary>
public interface IWritableFileProvider
{
    /// <summary>
    /// Creates a stream that writes the specified relative file path.
    /// </summary>
    Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew);

    /// <summary>Creates a directory when the destination is absent and its parent exists.</summary>
    DirectoryCreationResult CreateDirectory(string subpath);
}

/// <summary>The outcome of a directory creation attempt.</summary>
public enum DirectoryCreationResult
{
    Created,
    AlreadyExists,
    ParentNotFound,
    Forbidden
}
