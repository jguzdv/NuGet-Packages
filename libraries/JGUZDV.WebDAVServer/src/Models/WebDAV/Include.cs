using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Specifies additional properties to include in a PROPFIND response.</summary>
[Serializable]
[XmlType(TypeName = "include", Namespace = "DAV:")]
[XmlRoot("include")]
public class Include
{
    /// <summary>Gets or sets the property elements to include.</summary>
    [XmlAnyElement]
    public XmlElement[]? Any { get; set; }
}
