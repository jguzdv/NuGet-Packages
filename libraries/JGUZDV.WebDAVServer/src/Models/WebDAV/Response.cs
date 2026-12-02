using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents one resource response in a DAV multistatus body.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("response", Namespace = "DAV:", IsNullable = false)]
public class Response
{
    /// <summary>Gets or sets the resource URI.</summary>
    [XmlElement("href", DataType = "anyURI", Order = 0)]
    public string? Href { get; set; }

    /// <summary>Gets or sets the response entries, either status lines or property statuses.</summary>
    [XmlElement("href", typeof(string), DataType = "anyURI", Order = 1)]
    [XmlElement("propstat", typeof(PropStat), Order = 1)]
    [XmlElement("status", typeof(string), Order = 1)]
    [XmlChoiceIdentifier(nameof(ItemsElementName))]
    public object[]? Items { get; set; }

    /// <summary>Gets or sets the XML element names corresponding to <see cref="Items"/>.</summary>
    [XmlIgnore]
    public ResponseChoice[]? ItemsElementName { get; set; }

    /// <summary>Gets or sets any DAV error conditions for this resource.</summary>
    [XmlElement("error", Order = 3)]
    public Error? Error { get; set; }

    /// <summary>Gets or sets an optional description of this resource response.</summary>
    [XmlElement("responsedescription", Order = 4)]
    public string? ResponseDescription { get; set; }
}
