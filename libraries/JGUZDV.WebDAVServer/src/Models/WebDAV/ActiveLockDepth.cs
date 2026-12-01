using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
public enum ActiveLockDepth
{
    [XmlEnum("0")] Item0,
    [XmlEnum("1")] Item1,
    [XmlEnum("infinity")] Infinity
}
