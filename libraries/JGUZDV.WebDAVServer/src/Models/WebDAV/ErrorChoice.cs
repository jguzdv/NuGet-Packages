using System.Xml.Serialization;

namespace JGUZDV.WebDAVServer.Models.WebDAV;

/// <summary>Identifies the XML condition elements available in a DAV error body.</summary>
[Serializable]
[XmlType(Namespace = "DAV:", IncludeInSchema = false)]
public enum ErrorChoice
{
    /// <summary>An arbitrary extension condition.</summary>
    [XmlEnum("##any:")] Item,
    /// <summary>A protected property cannot be modified.</summary>
    [XmlEnum("cannot-modify-protected-property")] CannotModifyProtectedProperty,
    /// <summary>The lock token matches the request URI.</summary>
    [XmlEnum("lock-token-matches-request-uri")] LockTokenMatchesRequestUri,
    /// <summary>A lock token was submitted for the resource.</summary>
    [XmlEnum("lock-token-submitted")] LockTokenSubmitted,
    /// <summary>A conflicting lock exists.</summary>
    [XmlEnum("no-conflicting-lock")] NoConflictingLock,
    /// <summary>The request contains an external entity.</summary>
    [XmlEnum("no-external-entities")] NoExternalEntities,
    /// <summary>Live properties were preserved.</summary>
    [XmlEnum("preserved-live-properties")] PreservedLiveProperties,
    /// <summary>The requested PROPFIND depth is not supported.</summary>
    [XmlEnum("propfind-finite-depth")] PropFindFiniteDepth
}
