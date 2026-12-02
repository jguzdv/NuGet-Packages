using System.Globalization;
using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Ordered timeout preferences in a WebDAV Timeout header.</summary>
public sealed class TimeoutHeader
{
    private TimeoutHeader(IReadOnlyList<TimeoutPreference> values) => Values = values;

    /// <summary>Gets the timeout preferences in the order supplied by the client.</summary>
    public IReadOnlyList<TimeoutPreference> Values { get; }

    /// <summary>Parses an ordered Timeout header value list.</summary>
    /// <param name="input">The raw header values.</param>
    /// <param name="header">The parsed preferences when parsing succeeds; otherwise null.</param>
    /// <returns>true when all values are valid timeout preferences; otherwise false.</returns>
    public static bool TryParse(StringValues input, out TimeoutHeader? header)
    {
        header = null;
        var values = new List<TimeoutPreference>();
        foreach (var line in input)
        {
            if (line is null)
            {
                return false;
            }

            foreach (var part in line.Split(','))
            {
                var value = part.Trim(' ', '\t');
                if (value.Length == 0)
                {
                    return false;
                }

                if (value.Equals("Infinite", StringComparison.OrdinalIgnoreCase))
                {
                    values.Add(new TimeoutPreference(value, true, null));
                }
                else if (value.StartsWith("Second-", StringComparison.OrdinalIgnoreCase))
                {
                    if (!uint.TryParse(value.AsSpan(7), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
                    {
                        return false;
                    }

                    values.Add(new TimeoutPreference(value, false, TimeSpan.FromSeconds(seconds)));
                }
                else
                {
                    if (!value.All(IsTokenCharacter))
                    {
                        return false;
                    }

                    values.Add(new TimeoutPreference(value, false, null));
                }
            }
        }
        if (values.Count == 0)
        {
            return false;
        }

        header = new TimeoutHeader(values.AsReadOnly());
        return true;
    }

    private static bool IsTokenCharacter(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';
}

/// <summary>A timeout preference; unknown extensions retain their raw value and have no duration.</summary>
public sealed record TimeoutPreference(string RawValue, bool IsInfinite, TimeSpan? Duration);
