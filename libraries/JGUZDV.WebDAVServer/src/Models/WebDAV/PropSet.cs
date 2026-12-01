using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "prop-set", Namespace = "DAV:")]
[XmlRoot("prop-set")]
public class PropSet
{
    [XmlElement("prop")]
    public Prop? Prop { get; set; }
}
