namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>
/// A decoded, normalized, root-relative WebDAV path that binds to a minimal API catch-all route parameter.
/// The default value represents the root.
/// </summary>
public readonly record struct WebDAVPath
{
    private readonly string? _value;

    private WebDAVPath(string value)
    {
        _value = value.Length == 0 ? null : value;
    }

    /// <summary>
    /// Parses a URL-encoded path. An empty value represents the root.
    /// </summary>
    /// <exception cref="ArgumentNullException">The path is null.</exception>
    /// <exception cref="ArgumentException">The path is invalid or traverses above the root.</exception>
    public static WebDAVPath Parse(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        for (var index = 0; index < path.Length; index++)
        {
            if (path[index] != '%')
            {
                continue;
            }

            if (index + 2 >= path.Length || !Uri.IsHexDigit(path[index + 1]) || !Uri.IsHexDigit(path[index + 2]))
            {
                throw new ArgumentException("The path contains an invalid URL escape sequence.", nameof(path));
            }

            index += 2;
        }

        var decoded = Uri.UnescapeDataString(path);
        if (decoded.Contains('\\') || decoded.Any(char.IsControl))
        {
            throw new ArgumentException("The path must not contain backslashes or control characters.", nameof(path));
        }

        var segments = new List<string>();
        foreach (var segment in decoded.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count == 0)
                {
                    throw new ArgumentException("The path must not traverse above the root.", nameof(path));
                }

                segments.RemoveAt(segments.Count - 1);
            }
            else
            {
                segments.Add(segment);
            }
        }

        return new WebDAVPath(string.Join('/', segments));
    }

    /// <summary>
    /// Gets the decoded path without leading, trailing, empty, or dot segments.
    /// </summary>
    public string Value => _value ?? string.Empty;

    /// <summary>
    /// Gets the parent path, or null if this path represents the root.
    /// </summary>
    public WebDAVPath? Parent
    {
        get
        {
            if (Value.Length == 0)
            {
                return null;
            }

            var separator = Value.LastIndexOf('/');
            return new WebDAVPath(separator < 0 ? string.Empty : Value[..separator]);
        }
    }

    /// <inheritdoc />
    public override string ToString() => Value;

    /// <summary>
    /// Parses and normalizes a path. Minimal APIs return HTTP 400 when parsing fails.
    /// </summary>
    public static bool TryParse(string? value, out WebDAVPath result)
    {
        result = default;
        if (value is null)
        {
            return false;
        }

        try
        {
            result = Parse(value);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
