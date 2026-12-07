namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Values of the WebDAV Depth request header.</summary>
public enum DepthHeader
{
    /// <summary>Applies only to the resource itself.</summary>
    Zero,
    /// <summary>Applies to the resource and its immediate members.</summary>
    One,
    /// <summary>Applies to the resource and all descendants.</summary>
    Infinity
}

/// <summary>Parses WebDAV Depth header values.</summary>
public static class DepthHeaderParser
{
    /// <summary>An omitted or empty value represents infinite depth.</summary>
    public static bool TryParse(string? value, out DepthHeader depth)
    {
        if (string.IsNullOrEmpty(value) || value.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            depth = DepthHeader.Infinity;
            return true;
        }

        if (value == "0")
        {
            depth = DepthHeader.Zero;
            return true;
        }

        if (value == "1")
        {
            depth = DepthHeader.One;
            return true;
        }

        depth = default;
        return false;
    }
}
