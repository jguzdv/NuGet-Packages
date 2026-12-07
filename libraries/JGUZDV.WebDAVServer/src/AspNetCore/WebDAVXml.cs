using System.Text;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore;

/// <summary>Reads and writes WebDAV XML without enabling synchronous HTTP body IO.</summary>
public static class WebDAVXml
{
    private const int MaxRequestBytes = 1024 * 1024;

    internal static async ValueTask<T?> BindAsync<T>(HttpContext context) where T : class
    {
        var request = context.Request;
        var cancellationToken = context.RequestAborted;
        if (request.ContentLength > MaxRequestBytes)
        {
            throw new BadHttpRequestException("WebDAV XML request body exceeds the size limit.", StatusCodes.Status413PayloadTooLarge);
        }

        var buffer = new byte[8192];
        var count = await request.Body.ReadAsync(buffer, cancellationToken);
        if (count == 0)
        {
            return null;
        }

        MediaTypeHeaderValue? contentType = null;
        if (request.Headers.ContainsKey(HeaderNames.ContentType) &&
            (!MediaTypeHeaderValue.TryParse(request.ContentType, out contentType) ||
             !IsXmlMediaType(contentType.MediaType.Value)))
        {
            throw new BadHttpRequestException("WebDAV request body requires an XML media type.", StatusCodes.Status415UnsupportedMediaType);
        }

        Encoding? encoding = null;
        if (contentType is not null && contentType.Charset.HasValue)
        {
            try
            {
                encoding = Encoding.GetEncoding(HeaderUtilities.RemoveQuotes(contentType.Charset).Value!,
                    EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            }
            catch (ArgumentException ex)
            {
                throw new BadHttpRequestException("Unsupported WebDAV XML character set.", StatusCodes.Status415UnsupportedMediaType, ex);
            }
            catch (NotSupportedException ex)
            {
                throw new BadHttpRequestException("Unsupported WebDAV XML character set.", StatusCodes.Status415UnsupportedMediaType, ex);
            }
        }

        using var body = new MemoryStream();
        do
        {
            if (body.Length + count > MaxRequestBytes)
            {
                throw new BadHttpRequestException("WebDAV XML request body exceeds the size limit.", StatusCodes.Status413PayloadTooLarge);
            }

            await body.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            count = await request.Body.ReadAsync(buffer, cancellationToken);
        } while (count != 0);

        body.Position = 0;
        using var textReader = encoding is null ? null : new StreamReader(body, encoding, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxRequestBytes
        };
        using var reader = textReader is null ? XmlReader.Create(body, settings) : XmlReader.Create(textReader, settings);
        try
        {
            var value = (T?)Serializer<T>.Instance.Deserialize(reader);
            while (reader.Read()) { }
            return value ?? throw new BadHttpRequestException("WebDAV XML request body is empty.");
        }
        catch (InvalidOperationException ex)
        {
            throw new BadHttpRequestException("Invalid WebDAV XML request body.", StatusCodes.Status400BadRequest, ex);
        }
        catch (XmlException ex)
        {
            throw new BadHttpRequestException("Invalid WebDAV XML request body.", StatusCodes.Status400BadRequest, ex);
        }
        catch (DecoderFallbackException ex)
        {
            throw new BadHttpRequestException("Invalid WebDAV XML request encoding.", StatusCodes.Status400BadRequest, ex);
        }
    }

    private static bool IsXmlMediaType(string? mediaType) =>
        mediaType is not null &&
        (mediaType.Equals("application/xml", StringComparison.OrdinalIgnoreCase) ||
         mediaType.Equals("text/xml", StringComparison.OrdinalIgnoreCase) ||
         mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase));

    /// <summary>Creates an XML response for a generated WebDAV model.</summary>
    public static IResult Result<T>(T value, int statusCode = StatusCodes.Status200OK) where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return new XmlResult<T>(value, statusCode);
    }

    private static class Serializer<T> where T : class
    {
        internal static readonly XmlSerializer Instance = new(typeof(T));
    }

    private sealed class XmlResult<T>(T value, int statusCode) : IResult where T : class
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            using var body = new MemoryStream();
            using (var writer = XmlWriter.Create(body, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                CloseOutput = false
            }))
            {
                Serializer<T>.Instance.Serialize(writer, value);
            }

            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = "application/xml; charset=utf-8";
            httpContext.Response.ContentLength = body.Length;
            body.Position = 0;
            await body.CopyToAsync(httpContext.Response.Body, httpContext.RequestAborted);
        }
    }
}
