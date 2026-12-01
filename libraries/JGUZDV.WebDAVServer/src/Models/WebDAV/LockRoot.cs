using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "lockroot", Namespace = "DAV:")]
[XmlRoot("lockroot")]
public class LockRoot
{
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
