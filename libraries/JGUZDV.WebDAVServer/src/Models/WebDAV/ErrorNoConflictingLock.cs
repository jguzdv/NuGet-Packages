using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("errorNoconflictinglock")]
public class ErrorNoConflictingLock
{
    [XmlElement("href", DataType = "anyURI")]
    public string[]? Hrefs { get; set; }
}
