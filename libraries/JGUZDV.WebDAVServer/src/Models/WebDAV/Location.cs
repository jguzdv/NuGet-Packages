using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a location URI in a DAV response.</summary>
[Serializable]
[XmlType(TypeName = "location", Namespace = "DAV:")]
[XmlRoot("location")]
public class Location
{
    /// <summary>Gets or sets the location URI.</summary>
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
