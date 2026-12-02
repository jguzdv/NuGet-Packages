using System.Xml;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.AspNetCore;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a WebDAV lock request body.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("lockinfo", Namespace = "DAV:", IsNullable = false)]
public class LockInfo
{
    /// <summary>Binds a WebDAV XML request body; an empty body binds as null.</summary>
    public static ValueTask<LockInfo?> BindAsync(HttpContext context) => WebDAVXml.BindAsync<LockInfo>(context);

    /// <summary>Gets or sets the requested lock scope.</summary>
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    /// <summary>Gets or sets the requested lock type.</summary>
    [XmlElement("locktype")]
    public LockType? LockType { get; set; }

    /// <summary>Gets or sets the optional owner XML.</summary>
    [XmlAnyElement(Name = "owner", Namespace = "DAV:")]
    public XmlElement? Owner { get; set; }
}
