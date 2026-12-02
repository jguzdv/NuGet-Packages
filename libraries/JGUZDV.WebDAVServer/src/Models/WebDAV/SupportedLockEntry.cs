using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Describes one lock scope and type supported by a resource.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("supportedlockLockentry")]
public class SupportedLockEntry
{
    /// <summary>Gets or sets the supported lock scope.</summary>
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    /// <summary>Gets or sets the supported lock type.</summary>
    [XmlElement("locktype")]
    public LockType? LockType { get; set; }
}
