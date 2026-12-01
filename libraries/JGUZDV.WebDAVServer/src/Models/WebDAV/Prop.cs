using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "prop", Namespace = "DAV:")]
[XmlRoot("prop", Namespace = "DAV:", IsNullable = false)]
public class Prop
{
    [XmlAnyElement]
    public XmlElement[]? Any { get; set; }
}
