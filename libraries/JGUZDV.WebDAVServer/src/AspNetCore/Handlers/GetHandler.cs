using JGUZDV.WebDAVServer.AspNetCore.Handlers.Abstraction;
using JGUZDV.WebDAVServer.FileProviders;
using JGUZDV.WebDAVServer.Models.WebDAV.Headers;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace JGUZDV.WebDAVServer.AspNetCore.Handlers;

/// <summary>Handles GET and HEAD using files from the configured WebDAV provider.</summary>
public sealed class GetHandler(WebDAVFileProvider provider, IEntityTagGenerator entityTagGenerator, ILogger<GetHandler> logger) : IGetHandler, IHeadHandler
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    /// <summary>Returns the resource at the specified path.</summary>
    /// <param name="path">The decoded resource path.</param>
    /// <param name="headers">The parsed GET request headers.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The HTTP result for the GET request.</returns>
    public Task<IResult> HandleAsync(WebDAVPath path, GetHeaders headers, CancellationToken cancellationToken)
        => HandleAsync(path, (ReadHeaders)headers, cancellationToken);

    /// <inheritdoc />
    public Task<IResult> HandleAsync(WebDAVPath path, HeadHeaders headers, CancellationToken cancellationToken)
        => HandleAsync(path, (ReadHeaders)headers, cancellationToken);

    internal static string ContentType(string name) =>
        ContentTypes.TryGetContentType(name, out var type) ? type : "application/octet-stream";

    private async Task<IResult> HandleAsync(WebDAVPath path, ReadHeaders headers, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadAsync(path, headers, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogMessages.ReadFailed(logger, headers is HeadHeaders ? "HEAD" : "GET", path.Value, ex);
            throw;
        }
    }

    private async Task<IResult> ReadAsync(WebDAVPath path, ReadHeaders headers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var method = headers is HeadHeaders ? "HEAD" : "GET";
        if (headers.If is not null)
        {
            LogMessages.ReadRejected(logger, method, path.Value, StatusCodes.Status501NotImplemented, "WebDAV If conditions are not supported.");
            return Results.StatusCode(StatusCodes.Status501NotImplemented);
        }

        var file = provider.GetFileInfo(path.Value);
        if (!file.Exists || file.IsDirectory)
        {
            LogMessages.ReadRejected(logger, method, path.Value, StatusCodes.Status404NotFound, "The resource is missing or is a collection.");
            return Results.NotFound();
        }

        var tag = await entityTagGenerator.GetEntityTagAsync(file, cancellationToken);
        var stream = file.CreateReadStream();
        try
        {
            var result = Results.Stream(stream, ContentType(file.Name),
                lastModified: file.LastModified, entityTag: tag is null ? null : EntityTagHeaderValue.Parse(tag), enableRangeProcessing: true);
            return new ReadResult(result, headers, logger, method, path.Value);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private sealed class ReadResult(IResult result, ReadHeaders headers, ILogger logger, string method, string path) : IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            var request = context.Features.Get<IHttpRequestFeature>() ?? throw new InvalidOperationException("The HTTP request feature is unavailable.");
            var original = request.Headers;
            var snapshot = new HeaderDictionary();
            foreach (var header in original)
            {
                snapshot[header.Key] = header.Value;
            }
            Set(HeaderNames.IfMatch, headers.IfMatch);
            Set(HeaderNames.IfNoneMatch, headers.IfNoneMatch);
            Set(HeaderNames.IfModifiedSince, headers.IfModifiedSince);
            Set(HeaderNames.IfUnmodifiedSince, headers.IfUnmodifiedSince);
            Set(HeaderNames.Range, headers.Range);
            Set(HeaderNames.IfRange, headers.IfRange);

            // File results evaluate HTTP conditions against the request during execution.
            request.Headers = snapshot;
            try
            {
                await result.ExecuteAsync(context);
                if (context.Response.StatusCode >= StatusCodes.Status400BadRequest)
                {
                    LogMessages.ReadRejected(logger, method, path, context.Response.StatusCode, "HTTP condition or range evaluation rejected the read.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogMessages.ReadFailed(logger, method, path, ex);
                throw;
            }
            finally
            {
                request.Headers = original;
            }

            void Set(string name, StringValues value)
            {
                if (value.Count == 0)
                {
                    snapshot.Remove(name);
                }
                else
                {
                    snapshot[name] = value;
                }
            }
        }
    }
}
