using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents the status and properties for one resource response.</summary>
[Serializable]
[XmlType(TypeName = "propstat", Namespace = "DAV:")]
[XmlRoot("propstat")]
public class PropStat
{
    /// <summary>Gets or sets the properties associated with the status.</summary>
    [XmlElement("prop")]
    public Prop? Prop { get; set; }

    /// <summary>Gets or sets the HTTP status line.</summary>
    [XmlElement("status")]
    public string? Status { get; set; }

    /// <summary>Gets or sets any error conditions associated with the status.</summary>
    [XmlElement("error")]
    public Error? Error { get; set; }

    /// <summary>Gets or sets an optional description of the status.</summary>
    [XmlElement("responsedescription")]
    public string? ResponseDescription { get; set; }

    /// <summary>Gets or sets the optional location associated with the status.</summary>
    [XmlElement("location")]
    public Location? Location { get; set; }
}
