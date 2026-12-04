using System.Xml;
using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Represents a DAV error response body.</summary>
[Serializable]
[XmlType(AnonymousType = true, Namespace = "DAV:")]
[XmlRoot("error", Namespace = "DAV:", IsNullable = false)]
public class Error
{
    /// <summary>Gets or sets the conditions describing the error.</summary>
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

    /// <summary>Gets or sets the XML element names corresponding to <see cref="Items"/>.</summary>
    [XmlIgnore]
    public ErrorChoice[]? ItemsElementName { get; set; }
}
