using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum ErrorChoice
{
    [XmlEnum("##any:")] Item,
    [XmlEnum("cannot-modify-protected-property")] CannotModifyProtectedProperty,
    [XmlEnum("lock-token-matches-request-uri")] LockTokenMatchesRequestUri,
    [XmlEnum("lock-token-submitted")] LockTokenSubmitted,
    [XmlEnum("no-conflicting-lock")] NoConflictingLock,
    [XmlEnum("no-external-entities")] NoExternalEntities,
    [XmlEnum("preserved-live-properties")] PreservedLiveProperties,
    [XmlEnum("propfind-finite-depth")] PropFindFiniteDepth
}
