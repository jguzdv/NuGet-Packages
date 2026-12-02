using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a PROPPATCH action that removes properties.</summary>
[Serializable]
[XmlType(TypeName = "prop-remove", Namespace = "DAV:")]
[XmlRoot("prop-remove")]
public class PropRemove
{
    /// <summary>Gets or sets the properties to remove.</summary>
    [XmlElement("prop")]
    public Prop? Prop { get; set; }
}
