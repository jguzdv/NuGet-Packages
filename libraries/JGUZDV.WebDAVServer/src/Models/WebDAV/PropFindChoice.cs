using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum PropFindChoice
{
    [XmlEnum("allprop")] AllProp,
    [XmlEnum("include")] Include,
    [XmlEnum("prop")] Prop,
    [XmlEnum("propname")] PropName
}
