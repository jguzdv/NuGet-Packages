using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies resources for which submitted lock tokens were not accepted.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("errorLocktokensubmitted")]
public class ErrorLockTokenSubmitted
{
    /// <summary>Gets or sets the resource URIs associated with the submitted lock tokens.</summary>
    [XmlElement("href", DataType = "anyURI")]
    public string[]? Hrefs { get; set; }
}
