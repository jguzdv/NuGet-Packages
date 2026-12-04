using System.Xml;
using JGUZDV.WebDAVServer.FileProviders;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

internal static class PropertySidecar
{
    internal const string Suffix = ".webdavprops";

    internal static bool IsReserved(string path) =>
        path.Split('/').Any(segment => segment.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase));

    internal static string PathFor(string path, bool directory) => directory
        ? (path.Length == 0 ? "_.webdavprops" : path + "/_.webdavprops")
        : path + Suffix;

    internal static Dictionary<XmlQualifiedName, XmlElement> Read(WebDAVFileProvider provider, string path, bool directory)
    {
        var result = new Dictionary<XmlQualifiedName, XmlElement>();
        var info = provider.GetFileInfo(PathFor(path, directory));
        if (!info.Exists)
        {
            return result;
        }

        using var stream = info.CreateReadStream();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);
        if (document.DocumentElement is not { LocalName: "properties", NamespaceURI: "urn:jguzdv:webdav:sidecar" } root)
        {
            throw new InvalidDataException("Invalid WebDAV property sidecar.");
        }

        foreach (XmlNode node in root.ChildNodes)
        {
            if (node is XmlElement element && !result.TryAdd(new XmlQualifiedName(element.LocalName, element.NamespaceURI), element))
            {
                throw new InvalidDataException("Duplicate WebDAV property in sidecar.");
            }
        }
        return result;
    }

    internal static async Task UpdateAsync(WebDAVFileProvider provider, string path, bool directory, IReadOnlyList<(bool Set, XmlElement Element)> changes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var properties = Read(provider, path, directory);
        foreach (var (set, element) in changes)
        {
            var name = new XmlQualifiedName(element.LocalName, element.NamespaceURI);
            if (set)
            {
                properties[name] = element;
            }
            else
            {
                properties.Remove(name);
            }
        }
        var sidecar = PathFor(path, directory);
        if (properties.Count == 0)
        {
            if (provider.GetFileInfo(sidecar).Exists)
            {
                provider.Delete(sidecar);
            }

            return;
        }
        var document = new XmlDocument();
        var root = document.CreateElement("properties", "urn:jguzdv:webdav:sidecar");
        document.AppendChild(root);
        foreach (var property in properties.Values)
        {
            root.AppendChild(document.ImportNode(property, true));
        }

        using var buffer = new MemoryStream();
        document.Save(buffer);
        buffer.Position = 0;
        var mode = provider.GetFileInfo(sidecar).Exists ? FileMode.Truncate : FileMode.CreateNew;
        await using var output = provider.CreateWriteStream(sidecar, mode);
        await buffer.CopyToAsync(output, token);
    }

    internal static async Task CopyAsync(WebDAVFileProvider provider, string source, bool sourceDirectory, string destination, bool destinationDirectory, CancellationToken token)
    {
        var sourceInfo = provider.GetFileInfo(PathFor(source, sourceDirectory));
        if (!sourceInfo.Exists)
        {
            Delete(provider, destination, destinationDirectory);
            return;
        }
        await using var input = sourceInfo.CreateReadStream();
        await using var output = provider.CreateWriteStream(PathFor(destination, destinationDirectory), FileMode.Create);
        await input.CopyToAsync(output, token);
    }

    internal static void Delete(WebDAVFileProvider provider, string path, bool directory)
    {
        var sidecar = PathFor(path, directory);
        if (provider.GetFileInfo(sidecar).Exists)
        {
            provider.Delete(sidecar);
        }
    }
}
