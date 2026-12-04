namespace JGUZDV.WebDAVServer.FileProviders;

internal static class VirtualPath
{
    public static string NormalizeConfigurationPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!TryNormalize(path, out var normalized))
        {
            throw new ArgumentException("The virtual path must not contain empty, dot, or backslash segments.", nameof(path));
        }

        return normalized;
    }

    public static bool TryNormalize(string? path, out string normalized)
    {
        normalized = string.Empty;

        if (path is null || path.Contains('\\') || path.Contains('\0'))
        {
            return false;
        }

        path = path.Trim('/');
        if (path.Length == 0)
        {
            return true;
        }

        var segments = path.Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".."))
        {
            return false;
        }

        normalized = path;
        return true;
    }
}
