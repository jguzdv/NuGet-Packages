using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies a property-selection element in a PROPFIND body.</summary>
[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum PropFindChoice
{
    /// <summary>Requests all properties known to the server.</summary>
    [XmlEnum("allprop")] AllProp,
    /// <summary>Requests additional properties alongside allprop.</summary>
    [XmlEnum("include")] Include,
    /// <summary>Requests explicitly named properties.</summary>
    [XmlEnum("prop")] Prop,
    /// <summary>Requests the names of all properties.</summary>
    [XmlEnum("propname")] PropName
}
