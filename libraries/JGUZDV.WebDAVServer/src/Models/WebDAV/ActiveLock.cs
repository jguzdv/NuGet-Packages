using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "activelock", Namespace = "DAV:")]
[XmlRoot("activelock")]
public class ActiveLock
{
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    [XmlElement("locktype")]
    public LockType? LockType { get; set; }

    [XmlElement("depth")]
    public ActiveLockDepth Depth { get; set; }

    [XmlAnyElement(Name = "owner", Namespace = "DAV:")]
    public XmlElement? Owner { get; set; }

    [XmlElement("timeout")]
    public string? Timeout { get; set; }

    [XmlElement("locktoken")]
    public LockToken? LockToken { get; set; }

    [XmlElement("lockroot")]
    public LockRoot? LockRoot { get; set; }
}
