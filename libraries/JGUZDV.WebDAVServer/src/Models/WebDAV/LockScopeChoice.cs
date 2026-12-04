using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies a lock-scope marker in the XML model.</summary>
[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum LockScopeChoice
{
    /// <summary>An exclusive lock scope.</summary>
    [XmlEnum("exclusive")] Exclusive,
    /// <summary>A shared lock scope.</summary>
    [XmlEnum("shared")] Shared
}
