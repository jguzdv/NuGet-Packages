using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a multistatus response containing per-resource results.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("multistatus", Namespace = "DAV:", IsNullable = false)]
public class MultiStatus
{
    /// <summary>Gets or sets the responses for individual resources.</summary>
    [XmlElement("response")]
    public Response[]? Responses { get; set; }

    /// <summary>Gets or sets an optional description of the overall response.</summary>
    [XmlElement("responsedescription")]
    public string? ResponseDescription { get; set; }
}
