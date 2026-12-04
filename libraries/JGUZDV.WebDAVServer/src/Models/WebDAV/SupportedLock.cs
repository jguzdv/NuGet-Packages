using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Lists the lock types supported by a resource.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("supportedlock", Namespace = "DAV:", IsNullable = false)]
public class SupportedLock
{
    /// <summary>Gets or sets the supported lock scope and type combinations.</summary>
    [XmlElement("lockentry")]
    public SupportedLockEntry[]? LockEntries { get; set; }
}
