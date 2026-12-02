using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

internal static class HeaderParsing
{
    internal static bool ValidEntityTags(StringValues values)
    {
        if (values.Count == 0)
        {
            return true;
        }

        if (values.Any(value => value is null))
        {
            return false;
        }

        return EntityTagHeaderValue.TryParseStrictList(values.Select(value => value!).ToArray(), out var tags) && tags is { Count: > 0 } &&
            (tags.Count == 1 || tags.All(tag => tag.Tag != "*"));
    }

    internal static DepthHeader? OptionalDepth(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Depth", out var values))
        {
            return null;
        }

        if (!DepthHeaderParser.TryParse(values.ToString(), out var depth))
        {
            throw new BadHttpRequestException("Invalid Depth header.");
        }

        return depth;
    }
}
