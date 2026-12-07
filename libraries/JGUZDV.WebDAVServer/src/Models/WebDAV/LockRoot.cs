using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies the root resource covered by a lock.</summary>
[Serializable]
[XmlType(TypeName = "lockroot", Namespace = "DAV:")]
[XmlRoot("lockroot")]
public class LockRoot
{
    /// <summary>Gets or sets the lock root URI.</summary>
    [XmlElement("href", DataType = "anyURI")]
    public string? Href { get; set; }
}
