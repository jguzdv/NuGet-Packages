using System.Xml;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.AspNetCore;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("lockinfo", Namespace = "DAV:", IsNullable = false)]
public class LockInfo
{
    /// <summary>Binds a WebDAV XML request body; an empty body binds as null.</summary>
    public static ValueTask<LockInfo?> BindAsync(HttpContext context) => WebDAVXml.BindAsync<LockInfo>(context);

    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    [XmlElement("locktype")]
    public LockType? LockType { get; set; }

    [XmlAnyElement(Name = "owner", Namespace = "DAV:")]
    public XmlElement? Owner { get; set; }
}
