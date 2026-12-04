using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using JGUZDV.WebDAVServer.Models.WebDAV;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVModelTests
{
    private static readonly XNamespace Dav = "DAV:";

    [Fact]
    public void MultiStatusRoundTripsPropertiesErrorsAndResponseChoices()
    {
        const string xml = """
            <multistatus xmlns="DAV:" xmlns:c="urn:custom">
              <response>
                <href>/file</href>
                <propstat>
                  <prop><c:color>blue</c:color></prop>
                  <status>HTTP/1.1 200 OK</status>
                  <error><lock-token-submitted><href>/locked</href></lock-token-submitted></error>
                  <responsedescription>details</responsedescription>
                  <location><href>/new</href></location>
                </propstat>
                <responsedescription>response details</responsedescription>
              </response>
            </multistatus>
            """;
        var model = Deserialize<MultiStatus>(xml);
        var response = Assert.Single(model.Responses!);
        Assert.Equal("/file", response.Href);
        Assert.Equal(ResponseChoice.PropStat, Assert.Single(response.ItemsElementName!));
        var propStat = Assert.IsType<PropStat>(Assert.Single(response.Items!));
        Assert.Equal("blue", Assert.Single(propStat.Prop!.Any!).InnerText);
        Assert.Equal("/new", propStat.Location!.Href);
        Assert.Equal(ErrorChoice.LockTokenSubmitted, Assert.Single(propStat.Error!.ItemsElementName!));
        Assert.Equal("/locked", Assert.Single(Assert.IsType<ErrorLockTokenSubmitted>(Assert.Single(propStat.Error.Items!)).Hrefs!));

        var result = Serialize(model);
        var responseElement = Assert.Single(result.Root!.Elements(Dav + "response"));
        var propStatElement = Assert.Single(responseElement.Elements(Dav + "propstat"));
        Assert.Equal("blue", propStatElement.Element(Dav + "prop")!.Element(XName.Get("color", "urn:custom"))!.Value);
        Assert.Equal("HTTP/1.1 200 OK", propStatElement.Element(Dav + "status")!.Value);
        Assert.Equal("/locked", propStatElement.Element(Dav + "error")!.Element(Dav + "lock-token-submitted")!.Element(Dav + "href")!.Value);
        Assert.Equal("details", propStatElement.Element(Dav + "responsedescription")!.Value);
        Assert.Equal("/new", propStatElement.Element(Dav + "location")!.Element(Dav + "href")!.Value);
        Assert.Equal("response details", responseElement.Element(Dav + "responsedescription")!.Value);
    }

    [Fact]
    public void LockInfoAndSupportedLockPreserveNamesAndChoices()
    {
        const string xml = """
            <lockinfo xmlns="DAV:"><lockscope><shared/></lockscope><locktype><write/></locktype><owner><href>/owner</href></owner></lockinfo>
            """;
        var model = Deserialize<LockInfo>(xml);
        Assert.Equal(LockScopeChoice.Shared, model.LockScope!.ItemElementName);
        Assert.NotNull(model.LockType!.Item);
        Assert.Equal("/owner", model.Owner!.InnerText);
        var result = Serialize(model);
        Assert.Equal(Dav + "lockinfo", result.Root!.Name);
        Assert.NotNull(result.Root.Element(Dav + "lockscope")!.Element(Dav + "shared"));
        Assert.NotNull(result.Root.Element(Dav + "locktype")!.Element(Dav + "write"));
        Assert.Equal("/owner", result.Root.Element(Dav + "owner")!.Element(Dav + "href")!.Value);

        const string supportedXml = """
            <supportedlock xmlns="DAV:"><lockentry><lockscope><exclusive/></lockscope><locktype><write/></locktype></lockentry></supportedlock>
            """;
        var supported = Deserialize<SupportedLock>(supportedXml);
        Assert.Equal(LockScopeChoice.Exclusive, Assert.Single(supported.LockEntries!).LockScope!.ItemElementName);
        var supportedResult = Serialize(supported);
        Assert.NotNull(supportedResult.Root!.Element(Dav + "lockentry")!.Element(Dav + "lockscope")!.Element(Dav + "exclusive"));
    }

    [Fact]
    public void ActiveLockPreservesDepthAndChildNames()
    {
        const string xml = """
            <activelock><lockscope xmlns="DAV:"><exclusive/></lockscope><locktype xmlns="DAV:"><write/></locktype><depth xmlns="DAV:">infinity</depth><timeout xmlns="DAV:">Second-60</timeout><locktoken xmlns="DAV:"><href>opaquelocktoken:abc</href></locktoken><lockroot xmlns="DAV:"><href>/file</href></lockroot></activelock>
            """;
        var model = Deserialize<ActiveLock>(xml);
        Assert.Equal(ActiveLockDepth.Infinity, model.Depth);
        Assert.Equal("opaquelocktoken:abc", model.LockToken!.Href);
        Assert.Equal("/file", model.LockRoot!.Href);
        var result = Serialize(model);
        Assert.Equal("infinity", result.Root!.Element(Dav + "depth")!.Value);
        Assert.Equal("Second-60", result.Root.Element(Dav + "timeout")!.Value);
        Assert.Equal("opaquelocktoken:abc", result.Root.Element(Dav + "locktoken")!.Element(Dav + "href")!.Value);
        Assert.Equal("/file", result.Root.Element(Dav + "lockroot")!.Element(Dav + "href")!.Value);
    }

    [Fact]
    public void PropFindPreservesAllPropIncludeAndCustomElements()
    {
        const string xml = """
            <propfind xmlns="DAV:" xmlns:c="urn:custom"><allprop/><include><c:color/></include></propfind>
            """;
        var model = Deserialize<PropFind>(xml);
        Assert.Equal(new[] { PropFindChoice.AllProp, PropFindChoice.Include }, model.ItemsElementName);
        var include = Assert.IsType<Include>(model.Items![1]);
        Assert.Equal("urn:custom", Assert.Single(include.Any!).NamespaceURI);
        var result = Serialize(model);
        Assert.NotNull(result.Root!.Element(Dav + "allprop"));
        Assert.NotNull(result.Root.Element(Dav + "include")!.Element(XName.Get("color", "urn:custom")));
    }

    private static T Deserialize<T>(string xml) where T : class
    {
        using var reader = XmlReader.Create(new StringReader(xml));
        return Assert.IsType<T>(new XmlSerializer(typeof(T)).Deserialize(reader));
    }

    private static XDocument Serialize<T>(T model) where T : class
    {
        using var output = new StringWriter();
        new XmlSerializer(typeof(T)).Serialize(output, model);
        return XDocument.Parse(output.ToString());
    }
}
