using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum ResponseChoice
{
    [XmlEnum("href")] Href,
    [XmlEnum("propstat")] PropStat,
    [XmlEnum("status")] Status
}
