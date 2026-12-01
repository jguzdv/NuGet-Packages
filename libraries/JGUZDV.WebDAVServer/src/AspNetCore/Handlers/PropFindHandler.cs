using System.Globalization;
using System.Xml;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using Microsoft.Extensions.FileProviders;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles WebDAV PROPFIND requests; an empty request body is represented by null.</summary>
public interface IPropFindHandler
{
    Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropFind? request, CancellationToken cancellationToken);
}

/// <summary>Reads WebDAV properties from the configured provider.</summary>
public sealed class PropFindHandler(WebDAVFileProvider provider) : IPropFindHandler
{
    private const string Dav = "DAV:";
    private static readonly string[] PropertyNames = ["displayname", "resourcetype", "getlastmodified", "getcontentlength", "getcontenttype"];

    public Task<IResult> HandleAsync(HttpContext context, WebDAVPath? path, PropFind? request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Find(context, path, request, cancellationToken));
    }

    private IResult Find(HttpContext context, WebDAVPath? path, PropFind? request, CancellationToken cancellationToken)
    {
        var depth = context.Request.Headers["Depth"].ToString();
        if (depth.Length == 0 || depth.Equals("infinity", StringComparison.OrdinalIgnoreCase))
            return Results.Text("<?xml version=\"1.0\" encoding=\"utf-8\"?><D:error xmlns:D=\"DAV:\"><D:propfind-finite-depth /></D:error>", "application/xml; charset=utf-8", statusCode: StatusCodes.Status403Forbidden);
        if (depth is not ("0" or "1"))
            return Results.BadRequest();

        if (!TrySelectProperties(request, out var selection, out var names))
            return Results.BadRequest();

        var subpath = path?.Value ?? string.Empty;
        var info = provider.GetFileInfo(subpath);
        if (!info.Exists)
            return Results.NotFound();

        var href = (context.Request.PathBase + context.Request.Path).ToUriComponent();
        var responses = new List<Response> { CreateResponse(info, href, selection, names) };
        if (depth == "1" && info.IsDirectory)
        {
            var contents = provider.GetDirectoryContents(subpath);
            if (!contents.Exists)
                throw new IOException($"The directory '{subpath}' could not be enumerated.");
            foreach (var child in contents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                responses.Add(CreateResponse(child, href.TrimEnd('/') + "/" + Uri.EscapeDataString(child.Name), selection, names));
            }
        }

        return WebDAVXml.Result(new MultiStatus { Responses = responses.ToArray() }, StatusCodes.Status207MultiStatus);
    }

    private static bool TrySelectProperties(PropFind? request, out PropFindChoice selection, out XmlQualifiedName[] names)
    {
        selection = PropFindChoice.AllProp;
        names = [];
        if (request is null)
            return true;
        var choices = request.ItemsElementName;
        var items = request.Items;
        if (choices is null || items is null || choices.Length != items.Length || choices.Length == 0)
            return false;
        if (choices.Length == 1 && choices[0] == PropFindChoice.PropName)
        {
            selection = PropFindChoice.PropName;
            return true;
        }
        if (choices.Length == 1 && choices[0] == PropFindChoice.Prop && items[0] is Prop prop)
        {
            selection = PropFindChoice.Prop;
            names = Names(prop.Any);
            return true;
        }
        if (choices[0] == PropFindChoice.AllProp && (choices.Length == 1 ||
            (choices.Length == 2 && choices[1] == PropFindChoice.Include && items[1] is Include)))
        {
            if (choices.Length == 2)
                names = Names(((Include)items[1]).Any);
            return true;
        }
        return false;
    }

    private static XmlQualifiedName[] Names(XmlElement[]? elements) =>
        elements?.Select(element => new XmlQualifiedName(element.LocalName, element.NamespaceURI)).Distinct().ToArray() ?? [];

    private static Response CreateResponse(IFileInfo info, string href, PropFindChoice selection, XmlQualifiedName[] requested)
    {
        if (info.IsDirectory && !href.EndsWith('/'))
            href += "/";
        var document = new XmlDocument();
        var available = PropertyNames.Where(name => !info.IsDirectory || name is not ("getcontentlength" or "getcontenttype"))
            .Select(name => new XmlQualifiedName(name, Dav)).ToArray();
        var names = selection == PropFindChoice.Prop ? requested : available.Concat(requested).Distinct().ToArray();
        var found = new List<XmlElement>();
        var missing = new List<XmlElement>();
        foreach (var name in names)
        {
            var element = document.CreateElement(name.Name, name.Namespace);
            if (!available.Contains(name))
            {
                missing.Add(element);
                continue;
            }
            if (selection != PropFindChoice.PropName)
            {
                switch (name.Name)
                {
                    case "displayname": element.InnerText = info.Name; break;
                    case "getlastmodified": element.InnerText = info.LastModified.UtcDateTime.ToString("R", CultureInfo.InvariantCulture); break;
                    case "getcontentlength": element.InnerText = info.Length.ToString(CultureInfo.InvariantCulture); break;
                    case "getcontenttype": element.InnerText = GetHandler.ContentType(info.Name); break;
                    case "resourcetype" when info.IsDirectory: element.AppendChild(document.CreateElement("collection", Dav)); break;
                }
            }
            found.Add(element);
        }

        var stats = new List<PropStat>();
        if (found.Count > 0 || missing.Count == 0)
            stats.Add(new PropStat { Prop = new Prop { Any = found.ToArray() }, Status = "HTTP/1.1 200 OK" });
        if (missing.Count > 0)
            stats.Add(new PropStat { Prop = new Prop { Any = missing.ToArray() }, Status = "HTTP/1.1 404 Not Found" });
        return new Response
        {
            Href = href,
            Items = stats.Cast<object>().ToArray(),
            ItemsElementName = Enumerable.Repeat(ResponseChoice.PropStat, stats.Count).ToArray()
        };
    }
}
