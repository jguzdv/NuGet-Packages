using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(TypeName = "lockscope", Namespace = "DAV:")]
[XmlRoot("lockscope")]
public class LockScope
{
    [XmlElement("exclusive", typeof(object))]
    [XmlElement("shared", typeof(object))]
    [XmlChoiceIdentifier(nameof(ItemElementName))]
    public object? Item { get; set; }

    [XmlIgnore]
    public LockScopeChoice ItemElementName { get; set; }
}
