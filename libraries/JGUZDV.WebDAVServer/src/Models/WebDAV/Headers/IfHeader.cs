using System.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>A WebDAV If header, containing alternatives of AND-ed conditions.</summary>
public sealed class IfHeader
{
    private IfHeader(IReadOnlyList<IfHeaderList> lists) => Lists = lists;

    /// <summary>Gets the alternative condition lists parsed from the header.</summary>
    public IReadOnlyList<IfHeaderList> Lists { get; }

    /// <summary>Parses tagged or untagged condition lists without resolving resource URIs.</summary>
    public static bool TryParse(string value, out IfHeader? header)
    {
        ArgumentNullException.ThrowIfNull(value);
        header = null;
        var lists = new List<IfHeaderList>();
        var position = 0;
        bool? tagged = null;
        Uri? resource = null;
        SkipWhitespace();
        while (position < value.Length)
        {
            if (value[position] == '<')
            {
                if (tagged == false || !ReadUri(out resource))
                {
                    return false;
                }

                tagged = true;
                SkipWhitespace();
                if (position == value.Length || value[position] != '(')
                {
                    return false;
                }
            }
            else if (tagged is null)
            {
                tagged = false;
            }
            if (value[position++] != '(')
            {
                return false;
            }

            var conditions = new List<IfHeaderCondition>();
            SkipWhitespace();
            while (position < value.Length && value[position] != ')')
            {
                var not = false;
                if (value.AsSpan(position).StartsWith("Not", StringComparison.OrdinalIgnoreCase))
                {
                    position += 3;
                    if (position == value.Length || !IsWhitespace(value[position]))
                    {
                        return false;
                    }

                    not = true;
                    SkipWhitespace();
                }
                if (position == value.Length)
                {
                    return false;
                }

                if (value[position] == '<')
                {
                    if (!ReadUri(out var token) || !token!.IsAbsoluteUri)
                    {
                        return false;
                    }

                    conditions.Add(new IfHeaderCondition(not, token, null));
                }
                else if (value[position] == '[')
                {
                    var start = position + 1;
                    var quote = start < value.Length && value[start] == '"' ? start :
                        start + 2 < value.Length && value.AsSpan(start).StartsWith("W/\"", StringComparison.Ordinal) ? start + 2 : -1;
                    var close = quote < 0 ? -1 : value.IndexOf('"', quote + 1);
                    if (close < 0 || close + 1 >= value.Length || value[close + 1] != ']' ||
                        !EntityTagHeaderValue.TryParse(value[start..(close + 1)], out var etag))
                    {
                        return false;
                    }

                    conditions.Add(new IfHeaderCondition(not, null, etag));
                    position = close + 2;
                }
                else
                {
                    return false;
                }
                SkipWhitespace();
            }
            if (conditions.Count == 0 || position == value.Length)
            {
                return false;
            }

            position++;
            lists.Add(new IfHeaderList(resource, conditions.AsReadOnly()));
            SkipWhitespace();
            if (tagged == true && position < value.Length && value[position] is not ('<' or '('))
            {
                return false;
            }
        }
        if (lists.Count == 0)
        {
            return false;
        }

        header = new IfHeader(lists.AsReadOnly());
        return true;

        void SkipWhitespace()
        {
            while (position < value.Length && IsWhitespace(value[position]))
            {
                position++;
            }
        }

        bool ReadUri(out Uri? uri)
        {
            uri = null;
            var end = value.IndexOf('>', position + 1);
            if (end <= position + 1)
            {
                return false;
            }

            var text = value[(position + 1)..end];
            if (!Uri.IsWellFormedUriString(text, UriKind.RelativeOrAbsolute) ||
                !Uri.TryCreate(text, UriKind.RelativeOrAbsolute, out uri))
            {
                return false;
            }

            position = end + 1;
            return true;
        }
    }

    private static bool IsWhitespace(char value) => value is ' ' or '\t';
}

/// <summary>A resource tag and one list of conditions; a null resource tag refers to the request URI.</summary>
public sealed record IfHeaderList(Uri? ResourceTag, IReadOnlyList<IfHeaderCondition> Conditions);

/// <summary>A state-token or entity-tag condition, optionally negated.</summary>
public sealed record IfHeaderCondition(bool Not, Uri? StateToken, EntityTagHeaderValue? ETag);
