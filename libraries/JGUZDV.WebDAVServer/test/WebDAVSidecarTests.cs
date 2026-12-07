using System.Net;
using System.Text;
using System.Xml.Linq;
using JGUZDV.WebDAVServer.AspNetCore;
using JGUZDV.WebDAVServer.AspNetCore.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JGUZDV.WebDAVServer.Tests;

public class WebDAVSidecarTests
{
    [Fact]
    public async Task PropertiesPersistAndFollowResourceOperations()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-sidecars-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "folder"));
        await File.WriteAllTextAsync(Path.Combine(root, "folder", "file.txt"), "contents", TestContext.Current.CancellationToken);
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.MountWritablePhysicalDirectory("/files", root).MountPhysicalDirectory("/readonly", root));
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            var token = TestContext.Current.CancellationToken;
            await app.StartAsync(token);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            XNamespace dav = "DAV:";
            XNamespace custom = "urn:test";

            const string set = "<propertyupdate xmlns='DAV:' xmlns:t='urn:test'><set><prop><t:displayname t:attribute='value'><t:child>text</t:child></t:displayname></prop></set></propertyupdate>";
            using (var response = await Send(client, "PROPPATCH", "/dav/readonly/folder/file.txt", set, token))
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            using (var response = await Send(client, "PROPPATCH", "/dav/files/missing", set, token))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (var response = await Send(client, "PROPPATCH", "/dav/files/folder/file.txt", set, token))
            {
                Assert.Equal((HttpStatusCode)207, response.StatusCode);
            }

            Assert.True(File.Exists(Path.Combine(root, "folder", "file.txt.webdavprops")));
            using (var response = await Send(client, "PROPPATCH", "/dav/files/folder", set, token))
            {
                Assert.Equal((HttpStatusCode)207, response.StatusCode);
            }

            Assert.True(File.Exists(Path.Combine(root, "folder", "_.webdavprops")));
            const string ordered = "<propertyupdate xmlns='DAV:' xmlns:t='urn:test'><set><prop><t:other>first</t:other></prop></set><remove><prop><t:other/></prop></remove><set><prop><t:other>last</t:other></prop></set></propertyupdate>";
            using (var response = await Send(client, "PROPPATCH", "/dav/files/folder/file.txt", ordered, token))
            {
                Assert.Equal((HttpStatusCode)207, response.StatusCode);
            }

            using (var response = await Send(client, "PROPFIND", "/dav/files/folder/file.txt", null, token, ("Depth", "0")))
            {
                Assert.Equal("last", XDocument.Parse(await response.Content.ReadAsStringAsync(token)).Descendants(custom + "other").Single().Value);
            }

            using (var response = await Send(client, "PROPFIND", "/dav/files/folder/file.txt", "<propfind xmlns='DAV:' xmlns:t='urn:test'><prop><t:displayname/><displayname/></prop></propfind>", token, ("Depth", "0")))
            {
                var xml = XDocument.Parse(await response.Content.ReadAsStringAsync(token));
                var property = xml.Descendants(custom + "displayname").Single();
                Assert.Equal("value", property.Attribute(custom + "attribute")!.Value);
                Assert.Equal("text", property.Element(custom + "child")!.Value);
                Assert.Equal("file.txt", xml.Descendants(dav + "displayname").Single().Value);
            }
            using (var response = await Send(client, "PROPFIND", "/dav/files/folder", null, token, ("Depth", "1")))
            {
                var xml = XDocument.Parse(await response.Content.ReadAsStringAsync(token));
                Assert.Equal(2, xml.Descendants(dav + "response").Count());
                Assert.DoesNotContain("webdavprops", xml.ToString());
            }
            using (var response = await client.GetAsync("/dav/files/folder/file.txt.webdavprops", token))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (var response = await Send(client, "PUT", "/dav/files/folder/_.webdavprops", "bad", token))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (var response = await Send(client, "COPY", "/dav/files/folder/file.txt", null, token, ("Destination", new Uri(client.BaseAddress!, "/dav/files/folder/_.webdavprops").ToString())))
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            using (var response = await Send(client, "COPY", "/dav/files/folder", null, token, ("Destination", new Uri(client.BaseAddress!, "/dav/files/copy").ToString()), ("Depth", "0")))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }

            Assert.True(File.Exists(Path.Combine(root, "copy", "_.webdavprops")));
            Assert.False(File.Exists(Path.Combine(root, "copy", "file.txt")));
            using (var response = await Send(client, "MOVE", "/dav/files/folder/file.txt", null, token, ("Destination", new Uri(client.BaseAddress!, "/dav/files/copy/moved.txt").ToString())))
            {
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }

            Assert.False(File.Exists(Path.Combine(root, "folder", "file.txt.webdavprops")));
            Assert.True(File.Exists(Path.Combine(root, "copy", "moved.txt.webdavprops")));
            using (var response = await Send(client, "DELETE", "/dav/files/copy", null, token))
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            Assert.False(Directory.Exists(Path.Combine(root, "copy")));

            const string remove = "<propertyupdate xmlns='DAV:' xmlns:t='urn:test'><remove><prop><t:displayname/></prop></remove></propertyupdate>";
            using (var response = await Send(client, "PROPPATCH", "/dav/files/folder", remove, token))
            {
                Assert.Equal((HttpStatusCode)207, response.StatusCode);
            }

            Assert.False(File.Exists(Path.Combine(root, "folder", "_.webdavprops")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task ProtectedPropertyPreventsAllChanges()
    {
        var root = Path.Combine(Path.GetTempPath(), "webdav-sidecars-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(Path.Combine(root, "file"), "x", TestContext.Current.CancellationToken);
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddWebDAVServer().AddFileProvider(files => files.MountWritablePhysicalDirectory("/files", root));
            await using var app = builder.Build();
            app.MapWebDav("/dav");
            var token = TestContext.Current.CancellationToken;
            await app.StartAsync(token);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            const string body = "<propertyupdate xmlns='DAV:' xmlns:t='urn:test'><set><prop><t:test>value</t:test><getetag>bad</getetag></prop></set></propertyupdate>";
            using var response = await Send(client, "PROPPATCH", "/dav/files/file", body, token);
            Assert.Equal((HttpStatusCode)207, response.StatusCode);
            var xml = XDocument.Parse(await response.Content.ReadAsStringAsync(token));
            XNamespace dav = "DAV:";
            Assert.Contains(xml.Descendants(dav + "status"), status => status.Value.Contains("403"));
            Assert.Contains(xml.Descendants(dav + "status"), status => status.Value.Contains("424"));
            Assert.False(File.Exists(Path.Combine(root, "file.webdavprops")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, string method, string path, string? body, CancellationToken token, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/xml");
        }

        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return await client.SendAsync(request, token);
    }
}
