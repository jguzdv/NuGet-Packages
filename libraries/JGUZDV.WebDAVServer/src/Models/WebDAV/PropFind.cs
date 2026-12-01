using System.Xml;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.AspNetCore;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("propfind", Namespace = "DAV:", IsNullable = false)]
public class PropFind
{
    /// <summary>Binds a WebDAV XML request body; an empty body binds as null.</summary>
    public static ValueTask<PropFind?> BindAsync(HttpContext context) => WebDAVXml.BindAsync<PropFind>(context);

    [XmlElement("allprop", typeof(object))]
    [XmlElement("include", typeof(Include))]
    [XmlElement("prop", typeof(Prop))]
    [XmlElement("propname", typeof(object))]
    [XmlChoiceIdentifier(nameof(ItemsElementName))]
    public object[]? Items { get; set; }

    [XmlIgnore]
    public PropFindChoice[]? ItemsElementName { get; set; }
}
