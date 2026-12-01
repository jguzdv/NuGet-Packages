using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("errorLocktokensubmitted")]
public class ErrorLockTokenSubmitted
{
    [XmlElement("href", DataType = "anyURI")]
    public string[]? Hrefs { get; set; }
}
