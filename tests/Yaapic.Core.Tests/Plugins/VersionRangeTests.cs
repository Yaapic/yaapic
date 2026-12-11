using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Updates;

namespace Yaapic.Core.Tests.Plugins;

public class VersionRangeTests
{
    private static VersionRange Parse(string text)
    {
        Assert.True(VersionRange.TryParse(text, out var range, out var error), error);
        return range!;
    }

    [Theory]
    [InlineData(">=1.0.0", "1.0.0", true)]
    [InlineData(">=1.0.0", "0.9.9", false)]
    [InlineData(">1.0.0", "1.0.0", false)]
    [InlineData(">1.0.0", "1.0.1", true)]
    [InlineData("<=1.0.0", "1.0.0", true)]
    [InlineData("<=1.0.0", "1.0.1", false)]
    [InlineData("<1.0.0", "1.0.0", false)]
    [InlineData("<1.0.0", "0.9.0", true)]
    [InlineData("=1.2.3", "1.2.3", true)]
    [InlineData("=1.2.3", "1.2.4", false)]
    [InlineData(">=0.6.0 <1.0.0", "0.7.0", true)]
    [InlineData(">=0.6.0 <1.0.0", "1.0.0", false)]
    [InlineData(">=0.6.0 <1.0.0", "0.5.0", false)]
    [InlineData("<1.0.0", "1.0.0-beta", true)]
    [InlineData(">=1.0.0", "1.0.0-beta", false)]
    [InlineData(">=1.0.0-beta", "1.0.0", true)]
    public void Includes_checks_every_comparator(string range, string version, bool expected) =>
        Assert.Equal(expected, Parse(range).Includes(AppVersion.Parse(version)));

    [Fact]
    public void ToString_normalises_spacing() =>
        Assert.Equal(">=0.6.0 <1.0.0", Parse("  >=0.6.0    <1.0.0 ").ToString());

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1.0.0")]
    [InlineData(">=")]
    [InlineData(">=1.0")]
    [InlineData("~1.0.0")]
    [InlineData(">=1.0.0 foo")]
    public void Parse_errors(string text)
    {
        Assert.False(VersionRange.TryParse(text, out var range, out var error));
        Assert.Null(range);
        Assert.False(string.IsNullOrEmpty(error));
    }
}
