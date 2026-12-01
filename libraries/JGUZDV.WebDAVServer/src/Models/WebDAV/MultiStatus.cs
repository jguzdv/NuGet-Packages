using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("multistatus", Namespace = "DAV:", IsNullable = false)]
public class MultiStatus
{
    [XmlElement("response")]
    public Response[]? Responses { get; set; }

    [XmlElement("responsedescription")]
    public string? ResponseDescription { get; set; }
}
