using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a collection of WebDAV properties.</summary>
[Serializable]
[XmlType(TypeName = "prop", Namespace = "DAV:")]
[XmlRoot("prop", Namespace = "DAV:", IsNullable = false)]
public class Prop
{
    /// <summary>Gets or sets the property elements.</summary>
    [XmlAnyElement]
    public XmlElement[]? Any { get; set; }
}
