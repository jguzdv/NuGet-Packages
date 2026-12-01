using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "propstat", Namespace = "DAV:")]
[XmlRoot("propstat")]
public class PropStat
{
    [XmlElement("prop")]
    public Prop? Prop { get; set; }

    [XmlElement("status")]
    public string? Status { get; set; }

    [XmlElement("error")]
    public Error? Error { get; set; }

    [XmlElement("responsedescription")]
    public string? ResponseDescription { get; set; }

    [XmlElement("location")]
    public Location? Location { get; set; }
}
