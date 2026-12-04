using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.AspNetCore;

internal static class WebDAVDestination
{
    internal static WebDAVPath? Resolve(HttpContext context, StringValues values)
    {
        if (values.Count != 1 || !Uri.TryCreate(values[0], UriKind.Absolute, out var uri) ||
            !Uri.TryCreate($"{context.Request.Scheme}://{context.Request.Host}", UriKind.Absolute, out var origin) ||
            !string.Equals(uri.Scheme, origin.Scheme, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.IdnHost, origin.IdnHost, StringComparison.OrdinalIgnoreCase) || uri.Port != origin.Port ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.UserInfo.Length != 0)
        {
            return null;
        }

        var routeValue = context.GetRouteValue("path") as string;
        var requestPath = context.Request.Path.Value ?? string.Empty;
        string prefix;
        if (routeValue is null || routeValue == "/")
        {
            prefix = requestPath.TrimEnd('/');
        }
        else if (requestPath.EndsWith("/" + routeValue, StringComparison.OrdinalIgnoreCase))
        {
            prefix = requestPath[..^(routeValue.Length + 1)];
        }
        else
        {
            return null;
        }

        var uriPath = Uri.UnescapeDataString(uri.AbsolutePath);
        var mountPath = (context.Request.PathBase.Value ?? string.Empty) + prefix;
        if (!uriPath.Equals(mountPath, StringComparison.OrdinalIgnoreCase) &&
            !uriPath.StartsWith(mountPath + "/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return WebDAVPath.TryParse(uriPath[mountPath.Length..], out var destination) ? destination : null;
    }
}
