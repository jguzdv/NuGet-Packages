using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "prop-remove", Namespace = "DAV:")]
[XmlRoot("prop-remove")]
public class PropRemove
{
    [XmlElement("prop")]
    public Prop? Prop { get; set; }
}
