using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Depth values supported by the active-lock XML representation.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
public enum ActiveLockDepth
{
    /// <summary>The lock applies only to the resource itself.</summary>
    [XmlEnum("0")] Item0,
    /// <summary>The lock applies to the resource and its immediate members.</summary>
    [XmlEnum("1")] Item1,
    /// <summary>The lock applies to the resource and all descendants.</summary>
    [XmlEnum("infinity")] Infinity
}
