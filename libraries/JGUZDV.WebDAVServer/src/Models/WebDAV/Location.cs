using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "location", Namespace = "DAV:")]
[XmlRoot("location")]
public class Location
{
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
