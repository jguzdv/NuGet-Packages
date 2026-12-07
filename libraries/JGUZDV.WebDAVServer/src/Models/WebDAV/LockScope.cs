using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents the scope of a WebDAV lock.</summary>
[Serializable]
[XmlType(TypeName = "lockscope", Namespace = "DAV:")]
[XmlRoot("lockscope")]
public class LockScope
{
    /// <summary>Gets or sets the selected lock scope marker.</summary>
    [XmlElement("exclusive", typeof(object))]
    [XmlElement("shared", typeof(object))]
    [XmlChoiceIdentifier(nameof(ItemElementName))]
    public object? Item { get; set; }

    /// <summary>Gets or sets which lock-scope marker is selected in <see cref="Item"/>.</summary>
    [XmlIgnore]
    public LockScopeChoice ItemElementName { get; set; }
}
