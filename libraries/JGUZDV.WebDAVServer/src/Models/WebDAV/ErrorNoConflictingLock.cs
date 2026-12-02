using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies resources that have no conflicting lock.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("errorNoconflictinglock")]
public class ErrorNoConflictingLock
{
    /// <summary>Gets or sets the resource URIs associated with the condition.</summary>
    [XmlElement("href", DataType = "anyURI")]
    public string[]? Hrefs { get; set; }
}
