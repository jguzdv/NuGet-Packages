using JGUZDV.WebDAVServer.Models.WebDAV.Headers;

namespace JGUZDV.WebDAVServer.Tests;

public class DepthHeaderTests
{
    [Theory]
    [InlineData(null, DepthHeader.Infinity)]
    [InlineData("", DepthHeader.Infinity)]
    [InlineData("0", DepthHeader.Zero)]
    [InlineData("1", DepthHeader.One)]
    [InlineData("infinity", DepthHeader.Infinity)]
    [InlineData("INFINITY", DepthHeader.Infinity)]
    public void ParsesSupportedValues(string? value, DepthHeader expected)
    {
        Assert.True(DepthHeaderParser.TryParse(value, out var depth));
        Assert.Equal(expected, depth);
    }

    [Theory]
    [InlineData("2")]
    [InlineData(" 1 ")]
    [InlineData("0,1")]
    public void RejectsUnsupportedValues(string value)
    {
        Assert.False(DepthHeaderParser.TryParse(value, out _));
    }
}
