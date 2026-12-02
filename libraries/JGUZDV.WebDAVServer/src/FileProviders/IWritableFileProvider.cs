using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.FileProviders;

/// <summary>
/// Creates, replaces, and deletes files and directories in a provider.
/// </summary>
public interface IWritableFileProvider : IFileProvider
{
    /// <summary>
    /// Creates a stream that writes the specified relative file path.
    /// </summary>
    Stream CreateWriteStream(string subpath, FileMode fileMode = FileMode.CreateNew);

    /// <summary>Creates a directory when the destination is absent and its parent exists.</summary>
    DirectoryCreationResult CreateDirectory(string subpath);

    /// <summary>Deletes a file or an empty directory. Non-empty directories must not be deleted recursively.</summary>
    /// <exception cref="NotSupportedException">The provider does not support deletion of the specified path.</exception>
    void Delete(string subpath);
}

/// <summary>The outcome of a directory creation attempt.</summary>
public enum DirectoryCreationResult
{
    /// <summary>The directory was created.</summary>
    Created,
    /// <summary>The directory already exists.</summary>
    AlreadyExists,
    /// <summary>The parent directory does not exist.</summary>
    ParentNotFound,
    /// <summary>The provider does not allow creating the directory.</summary>
    Forbidden
}
