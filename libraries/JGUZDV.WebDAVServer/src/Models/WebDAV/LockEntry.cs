using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "lockentry", Namespace = "DAV:")]
[XmlRoot("lockentry")]
public class LockEntry
{
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    [XmlElement("locktype")]
    public LockType? LockType { get; set; }
}
