using System.Xml;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.AspNetCore;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("propertyupdate", Namespace = "DAV:", IsNullable = false)]
public class PropertyUpdate
{
    /// <summary>Binds a WebDAV XML request body; an empty body binds as null.</summary>
    public static ValueTask<PropertyUpdate?> BindAsync(HttpContext context) => WebDAVXml.BindAsync<PropertyUpdate>(context);

    [XmlElement("remove", typeof(PropRemove))]
    [XmlElement("set", typeof(PropSet))]
    public object[]? Items { get; set; }
}
