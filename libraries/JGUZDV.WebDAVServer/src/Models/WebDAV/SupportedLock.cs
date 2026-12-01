using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("supportedlock", Namespace = "DAV:", IsNullable = false)]
public class SupportedLock
{
    [XmlElement("lockentry")]
    public SupportedLockEntry[]? LockEntries { get; set; }
}
