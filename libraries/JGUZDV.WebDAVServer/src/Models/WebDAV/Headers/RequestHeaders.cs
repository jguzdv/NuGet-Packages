using Microsoft.Extensions.Primitives;

namespace JGUZDV.WebDAVServer.Models.WebDAV.Headers;

/// <summary>Conditional headers shared by WebDAV requests.</summary>
public abstract class ConditionalRequestHeaders
{
    protected ConditionalRequestHeaders(HttpRequest request)
    {
        if (request.Headers.TryGetValue("If", out var ifValues))
        {
            if (!IfHeader.TryParse(string.Join(" ", ifValues.ToArray()), out var ifHeader))
                throw new BadHttpRequestException("Invalid If header.");
            If = ifHeader;
        }
        IfMatch = request.Headers.IfMatch;
        IfNoneMatch = request.Headers.IfNoneMatch;
        IfModifiedSince = request.Headers.IfModifiedSince;
        IfUnmodifiedSince = request.Headers.IfUnmodifiedSince;
    }

    public IfHeader? If { get; }
    public StringValues IfMatch { get; }
    public StringValues IfNoneMatch { get; }
    public StringValues IfModifiedSince { get; }
    public StringValues IfUnmodifiedSince { get; }
}

/// <summary>Headers for OPTIONS.</summary>
public sealed class OptionsHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<OptionsHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new OptionsHeaders(context.Request));
}

/// <summary>Headers for MKCOL.</summary>
public sealed class MkColHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues ContentType { get; } = request.Headers.ContentType;
    public long? ContentLength { get; } = request.ContentLength;
    public static ValueTask<MkColHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MkColHeaders(context.Request));
}

/// <summary>Common headers for file retrieval.</summary>
public abstract class ReadHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues Range { get; } = request.Headers.Range;
    public StringValues IfRange { get; } = request.Headers.IfRange;
}

/// <summary>Headers for GET.</summary>
public sealed class GetHeaders(HttpRequest request) : ReadHeaders(request)
{
    public static ValueTask<GetHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new GetHeaders(context.Request));
}

/// <summary>Headers for HEAD.</summary>
public sealed class HeadHeaders(HttpRequest request) : ReadHeaders(request)
{
    public static ValueTask<HeadHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new HeadHeaders(context.Request));
}

/// <summary>Headers for PUT.</summary>
public sealed class PutHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public StringValues ContentType { get; } = request.Headers.ContentType;
    public long? ContentLength { get; } = request.ContentLength;
    public StringValues ContentRange { get; } = request.Headers.ContentRange;
    public static ValueTask<PutHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PutHeaders(context.Request));
}

/// <summary>Headers for DELETE.</summary>
public sealed class DeleteHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<DeleteHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new DeleteHeaders(context.Request));
}

/// <summary>Headers for PROPFIND.</summary>
public sealed class PropFindHeaders : ConditionalRequestHeaders
{
    public PropFindHeaders(HttpRequest request) : base(request)
    {
        if (!DepthHeaderParser.TryParse(request.Headers["Depth"].ToString(), out var depth))
            throw new BadHttpRequestException("Invalid Depth header.");
        Depth = depth;
    }

    public DepthHeader Depth { get; }
    public static ValueTask<PropFindHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropFindHeaders(context.Request));
}

/// <summary>Headers for PROPPATCH.</summary>
public sealed class PropPatchHeaders(HttpRequest request) : ConditionalRequestHeaders(request)
{
    public static ValueTask<PropPatchHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new PropPatchHeaders(context.Request));
}

/// <summary>Headers shared by COPY and MOVE.</summary>
public abstract class CopyMoveHeaders : ConditionalRequestHeaders
{
    protected CopyMoveHeaders(HttpRequest request) : base(request)
    {
        Destination = request.Headers["Destination"];
        if (request.Headers.TryGetValue("Overwrite", out var overwrite))
        {
            Overwrite = overwrite.ToString() switch
            {
                "T" => true,
                "F" => false,
                _ => throw new BadHttpRequestException("Invalid Overwrite header.")
            };
        }
        Depth = HeaderParsing.OptionalDepth(request);
    }

    public StringValues Destination { get; }
    public bool? Overwrite { get; }
    public DepthHeader? Depth { get; }
}

/// <summary>Headers for COPY.</summary>
public sealed class CopyHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    public static ValueTask<CopyHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new CopyHeaders(context.Request));
}

/// <summary>Headers for MOVE.</summary>
public sealed class MoveHeaders(HttpRequest request) : CopyMoveHeaders(request)
{
    public static ValueTask<MoveHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new MoveHeaders(context.Request));
}

/// <summary>Headers for LOCK.</summary>
public sealed class LockHeaders : ConditionalRequestHeaders
{
    public LockHeaders(HttpRequest request) : base(request)
    {
        Depth = HeaderParsing.OptionalDepth(request);
        if (request.Headers.TryGetValue("Timeout", out var values))
        {
            if (!TimeoutHeader.TryParse(values, out var timeout))
                throw new BadHttpRequestException("Invalid Timeout header.");
            Timeout = timeout;
        }
    }

    public DepthHeader? Depth { get; }
    public TimeoutHeader? Timeout { get; }
    public static ValueTask<LockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new LockHeaders(context.Request));
}

/// <summary>Headers for UNLOCK.</summary>
public sealed class UnlockHeaders : ConditionalRequestHeaders
{
    public UnlockHeaders(HttpRequest request) : base(request)
    {
        if (request.Headers.TryGetValue("Lock-Token", out var values))
        {
            var value = values.ToString();
            if (value.Length < 3 || value[0] != '<' || value[^1] != '>' ||
                !Uri.IsWellFormedUriString(value[1..^1], UriKind.Absolute) ||
                !Uri.TryCreate(value[1..^1], UriKind.Absolute, out var token))
                throw new BadHttpRequestException("Invalid Lock-Token header.");
            LockToken = token;
        }
    }

    public Uri? LockToken { get; }
    public static ValueTask<UnlockHeaders> BindAsync(HttpContext context) => ValueTask.FromResult(new UnlockHeaders(context.Request));
}

internal static class HeaderParsing
{
    internal static DepthHeader? OptionalDepth(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("Depth", out var values))
            return null;
        if (!DepthHeaderParser.TryParse(values.ToString(), out var depth))
            throw new BadHttpRequestException("Invalid Depth header.");
        return depth;
    }
}
