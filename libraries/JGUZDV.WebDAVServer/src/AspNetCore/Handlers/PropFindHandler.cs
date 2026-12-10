using System.Globalization;
using System.Xml;
using System.Xml.Serialization;

using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Reads WebDAV properties from the configured provider.</summary>
public sealed class PropFindHandler(WebDAVFileProvider provider, IAllPropNameProvider allPropNames, IEntityTagGenerator entityTagGenerator, IOptions<WebDAVServerOptions> options, IServiceProvider services, ILogger<PropFindHandler> logger) : IPropFindHandler
{
    private const string Dav = "DAV:";
    private const string Microsoft = "urn:schemas-microsoft-com:";
    private static readonly XmlSerializer ActiveLockSerializer = new(typeof(ActiveLock), new XmlRootAttribute("activelock") { Namespace = Dav });
    private static readonly string[] PropertyNames = ["displayname", "resourcetype", "getlastmodified", "getcontentlength", "getcontenttype", "supportedlock"];

    /// <summary>Returns properties for the specified resource.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="request">The optional property selection body.</param>
    /// <param name="headers">The parsed PROPFIND request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the PROPFIND request.</returns>
    public async Task<IResult> HandleAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadAsync(path, request, headers, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            LogMessages.ReadFailed(logger, "PROPFIND", path.Value, ex);
            throw;
        }
    }

    private async Task<IResult> ReadAsync(WebDAVPath path, PropFind? request, PropFindHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (headers.Depth == DepthHeader.Infinity)
        {
            LogMessages.ReadRejected(logger, "PROPFIND", path.Value, StatusCodes.Status403Forbidden, "Infinite-depth property enumeration is not supported.");
            return WebDAVErrorResult.PropFindFiniteDepth();
        }

        if (!TrySelectProperties(request, out var selection, out var names))
        {
            LogMessages.ReadRejected(logger, "PROPFIND", path.Value, StatusCodes.Status400BadRequest, "The property selection is invalid.");
            return Results.BadRequest();
        }

        var subpath = path.Value;
        var info = provider.GetFileInfo(subpath);
        if (!info.Exists)
        {
            LogMessages.ReadRejected(logger, "PROPFIND", path.Value, StatusCodes.Status404NotFound, "The resource does not exist.");
            return Results.NotFound();
        }

        var href = headers.RequestHref;
        var responses = new List<Response> { await CreateResponseAsync(info, subpath, href, selection, names, cancellationToken) };
        if (headers.Depth == DepthHeader.One && info.IsDirectory)
        {
            var contents = provider.GetDirectoryContents(subpath);
            if (!contents.Exists)
            {
                throw new IOException($"The directory '{subpath}' could not be enumerated.");
            }

            foreach (var child in contents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (PropertySidecar.IsReserved(child.Name))
                {
                    continue;
                }

                var childPath = subpath.Length == 0 ? child.Name : subpath + "/" + child.Name;
                responses.Add(await CreateResponseAsync(child, childPath, href.TrimEnd('/') + "/" + Uri.EscapeDataString(child.Name), selection, names, cancellationToken));
            }
        }

        return WebDAVXml.Result(new MultiStatus { Responses = responses.ToArray() }, StatusCodes.Status207MultiStatus);
    }

    private static bool TrySelectProperties(PropFind? request, out PropFindChoice selection, out XmlQualifiedName[] names)
    {
        selection = PropFindChoice.AllProp;
        names = [];
        if (request is null)
        {
            return true;
        }

        var choices = request.ItemsElementName;
        var items = request.Items;
        if (choices is null || items is null || choices.Length != items.Length || choices.Length == 0)
        {
            return false;
        }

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
            {
                names = Names(((Include)items[1]).Any);
            }

            return true;
        }
        return false;
    }

    private static XmlQualifiedName[] Names(XmlElement[]? elements) =>
        elements?.Select(element => new XmlQualifiedName(element.LocalName, element.NamespaceURI)).Distinct().ToArray() ?? [];

    private async Task<Response> CreateResponseAsync(IFileInfo info, string subpath, string href, PropFindChoice selection, XmlQualifiedName[] requested, CancellationToken cancellationToken)
    {
        if (info.IsDirectory && !href.EndsWith('/'))
        {
            href += "/";
        }

        var document = new XmlDocument();
        var available = PropertyNames.Where(name => !info.IsDirectory || name != "getcontentlength")
            .Select(name => new XmlQualifiedName(name, Dav)).ToList();
        bool Needs(string name, string ns = Dav) => selection != PropFindChoice.Prop || requested.Contains(new XmlQualifiedName(name, ns));
        var properties = info as IWebDAVProperties;
        var creationDate = Needs("creationdate") || Needs("Win32CreationTime", Microsoft) ? properties?.CreationDate : null;
        if (creationDate is not null)
        {
            available.Add(new XmlQualifiedName("creationdate", Dav));
            available.Add(new XmlQualifiedName("Win32CreationTime", Microsoft));
        }
        var entityTag = Needs("getetag") ? await entityTagGenerator.GetEntityTagAsync(info, cancellationToken) : null;
        if (entityTag is not null)
        {
            available.Add(new XmlQualifiedName("getetag", Dav));
        }
        var lockDiscovery = services.GetService<IWebDAVLockDiscovery>();
        var locks = Needs("lockdiscovery")
            ? (lockDiscovery is null ? null : await lockDiscovery.GetActiveLocksAsync(subpath, cancellationToken))
                ?? (lockDiscovery is null && !options.Value.SupportsClass2 && options.Value.SupportedLocks.Count == 0 ? Array.Empty<ActiveLock>() : null)
            : null;
        if (locks is not null)
        {
            available.Add(new XmlQualifiedName("lockdiscovery", Dav));
        }
        var lastAccessTime = Needs("Win32LastAccessTime", Microsoft) ? properties?.LastAccessTime : null;
        var lastWriteTime = Needs("Win32LastModifiedTime", Microsoft) ? properties?.LastWriteTime : null;
        var attributes = Needs("Win32FileAttributes", Microsoft) ? properties?.Attributes : null;
        if (lastAccessTime is not null)
        {
            available.Add(new XmlQualifiedName("Win32LastAccessTime", Microsoft));
        }

        if (lastWriteTime is not null)
        {
            available.Add(new XmlQualifiedName("Win32LastModifiedTime", Microsoft));
        }

        if (attributes is not null)
        {
            available.Add(new XmlQualifiedName("Win32FileAttributes", Microsoft));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var dead = PropertySidecar.Read(provider, subpath, info.IsDirectory);
        available.AddRange(dead.Keys.Where(name => !available.Contains(name)));

        var names = selection switch
        {
            PropFindChoice.Prop => requested,
            PropFindChoice.PropName => available.ToArray(),
            _ => allPropNames.GetNames(available).Where(available.Contains).Concat(requested).Distinct().ToArray()
        };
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
                if (dead.TryGetValue(name, out var stored))
                {
                    found.Add((XmlElement)document.ImportNode(stored, true));
                    continue;
                }
                switch (name.Name)
                {
                    case "displayname": element.InnerText = info.Name; break;
                    case "creationdate": element.InnerText = creationDate!.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture); break;
                    case "getetag": element.InnerText = entityTag!; break;
                    case "getlastmodified": element.InnerText = info.LastModified.UtcDateTime.ToString("R", CultureInfo.InvariantCulture); break;
                    case "getcontentlength": element.InnerText = info.Length.ToString(CultureInfo.InvariantCulture); break;
                    case "getcontenttype": element.InnerText = info.IsDirectory ? "httpd/unix-directory" : GetHandler.ContentType(info.Name); break;
                    case "resourcetype" when info.IsDirectory: element.AppendChild(document.CreateElement("collection", Dav)); break;
                    case "supportedlock":
                        foreach (var scope in options.Value.SupportedLocks.Distinct())
                        {
                            var entry = document.CreateElement("lockentry", Dav);
                            var lockScope = document.CreateElement("lockscope", Dav);
                            var scopeName = scope switch { WebDAVLockScope.Exclusive => "exclusive", WebDAVLockScope.Shared => "shared", _ => throw new InvalidOperationException("Invalid configured lock scope.") };
                            lockScope.AppendChild(document.CreateElement(scopeName, Dav));
                            var lockType = document.CreateElement("locktype", Dav);
                            lockType.AppendChild(document.CreateElement("write", Dav));
                            entry.AppendChild(lockScope);
                            entry.AppendChild(lockType);
                            element.AppendChild(entry);
                        }
                        break;
                    case "lockdiscovery":
                        foreach (var activeLock in locks!)
                        {
                            var lockDocument = new XmlDocument();
                            using var writer = lockDocument.CreateNavigator()!.AppendChild();
                            ActiveLockSerializer.Serialize(writer, activeLock);
                            writer.Close();
                            element.AppendChild(document.ImportNode(lockDocument.DocumentElement!, true));
                        }
                        break;
                    case "Win32CreationTime": element.InnerText = creationDate!.Value.UtcDateTime.ToString("R", CultureInfo.InvariantCulture); break;
                    case "Win32LastAccessTime": element.InnerText = lastAccessTime!.Value.UtcDateTime.ToString("R", CultureInfo.InvariantCulture); break;
                    case "Win32LastModifiedTime": element.InnerText = lastWriteTime!.Value.UtcDateTime.ToString("R", CultureInfo.InvariantCulture); break;
                    case "Win32FileAttributes": element.InnerText = ((uint)attributes!.Value).ToString("X8", CultureInfo.InvariantCulture); break;
                }
            }
            found.Add(element);
        }

        var stats = new List<PropStat>();
        if (found.Count > 0 || missing.Count == 0)
        {
            stats.Add(new PropStat { Prop = new Prop { Any = found.ToArray() }, Status = "HTTP/1.1 200 OK" });
        }

        if (missing.Count > 0)
        {
            stats.Add(new PropStat { Prop = new Prop { Any = missing.ToArray() }, Status = "HTTP/1.1 404 Not Found" });
        }

        return new Response
        {
            Href = href,
            Items = stats.Cast<object>().ToArray(),
            ItemsElementName = Enumerable.Repeat(ResponseChoice.PropStat, stats.Count).ToArray()
        };
    }
}
