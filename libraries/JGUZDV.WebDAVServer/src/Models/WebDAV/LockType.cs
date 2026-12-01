using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "locktype", Namespace = "DAV:")]
[XmlRoot("locktype")]
public class LockType
{
    [XmlElement("write")]
    public object? Item { get; set; }
}
