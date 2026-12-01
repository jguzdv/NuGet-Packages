using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "locktoken", Namespace = "DAV:")]
[XmlRoot("locktoken")]
public class LockToken
{
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
