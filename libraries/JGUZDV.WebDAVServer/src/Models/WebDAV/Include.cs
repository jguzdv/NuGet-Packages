using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "include", Namespace = "DAV:")]
[XmlRoot("include")]
public class Include
{
    [XmlAnyElement]
    public XmlElement[]? Any { get; set; }
}
