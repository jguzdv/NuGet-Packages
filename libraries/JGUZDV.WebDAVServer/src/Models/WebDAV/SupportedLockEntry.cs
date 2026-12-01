using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("supportedlockLockentry")]
public class SupportedLockEntry
{
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    [XmlElement("locktype")]
    public LockType? LockType { get; set; }
}
