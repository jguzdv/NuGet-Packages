using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("response", Namespace = "DAV:", IsNullable = false)]
public class Response
{
    [XmlElement("href", DataType = "anyURI", Order = 0)]
    public string? Href { get; set; }

    [XmlElement("href", typeof(string), DataType = "anyURI", Order = 1)]
    [XmlElement("propstat", typeof(PropStat), Order = 1)]
    [XmlElement("status", typeof(string), Order = 1)]
    [XmlChoiceIdentifier(nameof(ItemsElementName))]
    public object[]? Items { get; set; }

    [XmlIgnore]
    public ResponseChoice[]? ItemsElementName { get; set; }

    [XmlElement("error", Order = 3)]
    public Error? Error { get; set; }

    [XmlElement("responsedescription", Order = 4)]
    public string? ResponseDescription { get; set; }
}
