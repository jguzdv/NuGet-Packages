using System.Xml;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.AspNetCore;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a WebDAV PROPFIND request body.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("propfind", Namespace = "DAV:", IsNullable = false)]
public class PropFind
{
    /// <summary>Binds a WebDAV XML request body; an empty body binds as null.</summary>
    public static ValueTask<PropFind?> BindAsync(HttpContext context) => WebDAVXml.BindAsync<PropFind>(context);

    /// <summary>Gets or sets the requested property selection elements.</summary>
    [XmlElement("allprop", typeof(object))]
    [XmlElement("include", typeof(Include))]
    [XmlElement("prop", typeof(Prop))]
    [XmlElement("propname", typeof(object))]
    [XmlChoiceIdentifier(nameof(ItemsElementName))]
    public object[]? Items { get; set; }

    /// <summary>Gets or sets the XML element names corresponding to <see cref="Items"/>.</summary>
    [XmlIgnore]
    public PropFindChoice[]? ItemsElementName { get; set; }
}
