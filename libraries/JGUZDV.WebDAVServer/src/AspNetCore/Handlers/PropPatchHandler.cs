using System.Xml;
using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Updates persistent WebDAV dead properties.</summary>
public sealed class PropPatchHandler(WebDAVFileProvider provider, ILogger<PropPatchHandler> logger, WebDAVLockValidator? locks = null) : IPropPatchHandler
{
    private static readonly HashSet<string> DavLive = ["displayname", "resourcetype", "getlastmodified", "getcontentlength", "getcontenttype", "supportedlock", "creationdate", "getetag", "lockdiscovery"];
    private static readonly HashSet<string> MicrosoftLive = ["Win32CreationTime", "Win32LastAccessTime", "Win32LastModifiedTime", "Win32FileAttributes"];

    /// <inheritdoc />
    public async Task<IResult> HandleAsync(WebDAVPath path, PropertyUpdate request, PropPatchHeaders headers, CancellationToken cancellationToken)
    {
        if (!HeaderParsing.ValidEntityTags(headers.IfMatch) || !HeaderParsing.ValidEntityTags(headers.IfNoneMatch))
        {
            return Results.BadRequest();
        }

        if (headers.IfMatch.Count > 0 || headers.IfNoneMatch.Count > 0 || headers.IfUnmodifiedSince.Count > 0 || (locks is null && headers.If is not null))
        {
            return Results.StatusCode(StatusCodes.Status501NotImplemented);
        }

        var info = provider.GetFileInfo(path.Value);
        if (!info.Exists)
        {
            return Results.NotFound();
        }

        if (locks is not null)
        {
            var validation = await locks.ValidateAsync(path, headers, cancellationToken);
            if (validation is not null)
            {
                return validation;
            }
        }
        if (request.Items is null || request.Items.Length == 0)
        {
            return Results.BadRequest();
        }

        var changes = new List<(bool Set, XmlElement Element)>();
        foreach (var item in request.Items)
        {
            var prop = item switch { PropSet set => set.Prop, PropRemove remove => remove.Prop, _ => null };
            if (prop?.Any is not { Length: > 0 } elements)
            {
                return Results.BadRequest();
            }

            changes.AddRange(elements.Select(element => (item is PropSet, element)));
        }
        static bool Protected(XmlElement element) =>
            (element.NamespaceURI == "DAV:" && DavLive.Contains(element.LocalName)) ||
            (element.NamespaceURI == "urn:schemas-microsoft-com:" && MicrosoftLive.Contains(element.LocalName));
        var failed = changes.Any(change => Protected(change.Element));
        if (failed)
        {
            LogMessages.ProtectedPropertyUpdateRejected(logger, path.Value);
        }
        if (!failed)
        {
            try
            {
                await PropertySidecar.UpdateAsync(provider, path.Value, info.IsDirectory, changes, cancellationToken);
            }
            catch (NotSupportedException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
            catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        }
        var document = new XmlDocument();
        var groups = changes.GroupBy(change => failed ? (Protected(change.Element) ? 403 : 424) : 200);
        var stats = groups.Select(group => new PropStat
        {
            Prop = new Prop { Any = group.Select(change => document.CreateElement(change.Element.LocalName, change.Element.NamespaceURI)).ToArray() },
            Status = group.Key switch { 200 => "HTTP/1.1 200 OK", 403 => "HTTP/1.1 403 Forbidden", _ => "HTTP/1.1 424 Failed Dependency" },
            Error = group.Key == 403 ? new Error { Items = [new object()], ItemsElementName = [ErrorChoice.CannotModifyProtectedProperty] } : null
        }).ToArray();
        return WebDAVXml.Result(new MultiStatus { Responses = [new Response { Href = headers.ResourceHref, Items = stats.Cast<object>().ToArray(), ItemsElementName = Enumerable.Repeat(ResponseChoice.PropStat, stats.Length).ToArray() }] }, StatusCodes.Status207MultiStatus);
    }
}
