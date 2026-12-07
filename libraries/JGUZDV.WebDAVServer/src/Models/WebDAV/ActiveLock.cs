using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents an active WebDAV lock in a DAV XML response.</summary>
[Serializable]
[XmlType(TypeName = "activelock", Namespace = "DAV:")]
[XmlRoot("activelock")]
public class ActiveLock
{
    /// <summary>Gets or sets the lock scope.</summary>
    [XmlElement("lockscope")]
    public LockScope? LockScope { get; set; }

    /// <summary>Gets or sets the lock type.</summary>
    [XmlElement("locktype")]
    public LockType? LockType { get; set; }

    /// <summary>Gets or sets the lock depth.</summary>
    [XmlElement("depth")]
    public ActiveLockDepth Depth { get; set; }

    /// <summary>Gets or sets the optional lock owner XML.</summary>
    [XmlAnyElement(Name = "owner", Namespace = "DAV:")]
    public XmlElement? Owner { get; set; }

    /// <summary>Gets or sets the lock timeout value.</summary>
    [XmlElement("timeout")]
    public string? Timeout { get; set; }

    /// <summary>Gets or sets the lock token.</summary>
    [XmlElement("locktoken")]
    public LockToken? LockToken { get; set; }

    /// <summary>Gets or sets the root URI of the lock.</summary>
    [XmlElement("lockroot")]
    public LockRoot? LockRoot { get; set; }
}
