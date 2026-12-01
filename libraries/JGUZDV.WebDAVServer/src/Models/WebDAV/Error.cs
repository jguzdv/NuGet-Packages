using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("error", Namespace = "DAV:", IsNullable = false)]
public class Error
{
    [XmlAnyElement]
    [XmlElement("cannot-modify-protected-property", typeof(object))]
    [XmlElement("lock-token-matches-request-uri", typeof(object))]
    [XmlElement("lock-token-submitted", typeof(ErrorLockTokenSubmitted))]
    [XmlElement("no-conflicting-lock", typeof(ErrorNoConflictingLock))]
    [XmlElement("no-external-entities", typeof(object))]
    [XmlElement("preserved-live-properties", typeof(object))]
    [XmlElement("propfind-finite-depth", typeof(object))]
    [XmlChoiceIdentifier(nameof(ItemsElementName))]
    public object[]? Items { get; set; }

    [XmlIgnore]
    public ErrorChoice[]? ItemsElementName { get; set; }
}
