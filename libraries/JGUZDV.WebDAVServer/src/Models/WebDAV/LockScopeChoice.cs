using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum LockScopeChoice
{
    [XmlEnum("exclusive")] Exclusive,
    [XmlEnum("shared")] Shared
}
