using NetBench.Features.Scenarios.Domain;
using Xunit;

namespace NetBench.Tests;

public class TargetUrlTests
{
    [Theory]
    [InlineData("https://api.shop.dev", "orders", "https://api.shop.dev/orders")]
    [InlineData("https://api.shop.dev", "/orders", "https://api.shop.dev/orders")]
    [InlineData("https://api.shop.dev/v1/", "/orders?q=1", "https://api.shop.dev/v1/orders?q=1")]
    [InlineData("https://api.shop.dev/v1/", "orders", "https://api.shop.dev/v1/orders")]
    [InlineData("https://api.shop.dev/search", "?q=1", "https://api.shop.dev/search?q=1")]
    [InlineData("https://api.shop.dev/v1/", "/", "https://api.shop.dev/v1/")]
    [InlineData("https://api.shop.dev/v1", "", "https://api.shop.dev/v1")]
    [InlineData("https://api.shop.dev/v1", null, "https://api.shop.dev/v1")]
    public void CombinesStepPathWithTarget(string target, string? path, string expected) =>
        Assert.Equal(expected, TargetUrl.Combine(target, path));

    [Theory]
    [InlineData("orders")]
    [InlineData(".evil.com/x")]
    [InlineData("@evil.com/x")]
    [InlineData(":8080/x")]
    public void StepPathNeverChangesTheHost(string path)
    {
        var url = new Uri(TargetUrl.Combine("https://api.shop.dev", path));

        Assert.Equal("api.shop.dev", url.Host);
        Assert.Equal(443, url.Port);
    }

    [Theory]
    [InlineData("https://api.example.com")]
    [InlineData("http://localhost:8080/health")]
    [InlineData("  https://example.com/path?q=1  ")]
    public void AcceptsAbsoluteHttpUrls(string target) =>
        Assert.True(TargetUrl.IsValid(target));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("example.com")]
    [InlineData("ftp://example.com")]
    [InlineData("https://")]
    [InlineData("https://exa mple.com")]
    public void RejectsMissingOrUnsupportedUrls(string? target) =>
        Assert.False(TargetUrl.IsValid(target));

    [Theory]
    [InlineData("example.com", "https://example.com")]
    [InlineData("  example.com/api  ", "https://example.com/api")]
    [InlineData("http://localhost:5000", "http://localhost:5000")]
    [InlineData("HTTPS://Example.com", "HTTPS://Example.com")]
    public void NormalizeAddsHttpsWhenSchemeIsMissing(string input, string expected)
    {
        Assert.True(TargetUrl.TryNormalize(input, out var url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ftp://example.com")]
    [InlineData("exa mple.com")]
    [InlineData("://")]
    public void NormalizeRejectsInvalidInput(string input)
    {
        Assert.False(TargetUrl.TryNormalize(input, out var url));
        Assert.Null(url);
    }

    [Theory]
    [InlineData("api.example.com/health", TargetProblem.None)]
    [InlineData("http://localhost:8080", TargetProblem.None)]
    [InlineData(null, TargetProblem.Empty)]
    [InlineData("   ", TargetProblem.Empty)]
    [InlineData("http://", TargetProblem.NoHost)]
    [InlineData("HTTPS:///", TargetProblem.NoHost)]
    [InlineData("ftp://example.com", TargetProblem.UnsupportedScheme)]
    [InlineData("two words", TargetProblem.Invalid)]
    [InlineData("http://two words", TargetProblem.Invalid)]
    public void ExplainsWhyTheAddressIsRejected(string? input, TargetProblem expected) =>
        Assert.Equal(expected, TargetUrl.FindProblem(input));

    [Theory]
    [InlineData("https://api.shop.dev/health/", "api.shop.dev/health")]
    [InlineData("http://192.168.1.10:8080", "192.168.1.10:8080")]
    [InlineData("not an address", "not an address")]
    public void ShortNameDropsTheScheme(string target, string expected) =>
        Assert.Equal(expected, TargetUrl.ShortName(target));
}
