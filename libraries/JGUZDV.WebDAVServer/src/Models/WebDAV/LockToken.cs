using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents the state token associated with a WebDAV lock.</summary>
[Serializable]
[XmlType(TypeName = "locktoken", Namespace = "DAV:")]
[XmlRoot("locktoken")]
public class LockToken
{
    /// <summary>Gets or sets the lock token URI.</summary>
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
