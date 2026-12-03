using System.Xml;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Chooses the available properties included in an allprop response.</summary>
public interface IAllPropNameProvider
{
    /// <summary>Selects from the available property names for the current request.</summary>
    IEnumerable<XmlQualifiedName> GetNames(IReadOnlyCollection<XmlQualifiedName> available);
}

/// <summary>Includes Microsoft extension properties for recognized Microsoft clients.</summary>
public sealed class AllPropNameProvider(IWebDAVUserAgentAccessor userAgent) : IAllPropNameProvider
{
    /// <inheritdoc />
    public IEnumerable<XmlQualifiedName> GetNames(IReadOnlyCollection<XmlQualifiedName> available) =>
        userAgent.IsMicrosoft ? available : available.Where(name => name.Namespace != "urn:schemas-microsoft-com:");
}
