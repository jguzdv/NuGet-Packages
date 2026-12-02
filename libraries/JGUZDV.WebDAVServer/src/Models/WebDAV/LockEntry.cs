using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Describes a supported WebDAV lock combination.</summary>
[Serializable]
[XmlType(TypeName = "lockentry", Namespace = "DAV:")]
[XmlRoot("lockentry")]
public class LockEntry
{
    /// <summary>Gets or sets the supported lock scope.</summary>
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    /// <summary>Gets or sets the supported lock type.</summary>
    [XmlElement("locktype")]
    public LockType? LockType { get; set; }
}
