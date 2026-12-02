using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies a response entry element in the XML model.</summary>
[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum ResponseChoice
{
    /// <summary>A resource URI entry.</summary>
    [XmlEnum("href")] Href,
    /// <summary>A property-specific status entry.</summary>
    [XmlEnum("propstat")] PropStat,
    /// <summary>A resource-wide status entry.</summary>
    [XmlEnum("status")] Status
}
