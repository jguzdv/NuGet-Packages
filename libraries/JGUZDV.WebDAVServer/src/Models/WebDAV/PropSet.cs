using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a PROPPATCH action that sets properties.</summary>
[Serializable]
[XmlType(TypeName = "prop-set", Namespace = "DAV:")]
[XmlRoot("prop-set")]
public class PropSet
{
    /// <summary>Gets or sets the properties and values to set.</summary>
    [XmlElement("prop")]
    public Prop? Prop { get; set; }
}
