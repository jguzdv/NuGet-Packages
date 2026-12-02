using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents the type of a WebDAV lock.</summary>
[Serializable]
[XmlType(TypeName = "locktype", Namespace = "DAV:")]
[XmlRoot("locktype")]
public class LockType
{
    /// <summary>Gets or sets the write-lock marker.</summary>
    [XmlElement("write")]
    public object? Item { get; set; }
}
