using Pinventory.Services;

namespace Pinventory.Tests;

public class AppVersionTests
{
    [Theory]
    [InlineData("1.2.3", "1.2.3-dev.5")]      // stabil vor Vorabversion
    [InlineData("1.2.3-dev.10", "1.2.3-dev.9")] // Build-Nummer numerisch, nicht als Text
    [InlineData("1.2.3-dev.1", "1.2.2")]
    [InlineData("v1.10.0", "1.9.9")]
    [InlineData("2", "1.99")]
    [InlineData("1.0.0", "kaputt")]
    public void Newer_is_greater(string newer, string older)
    {
        Assert.True(AppVersion.Parse(newer) > AppVersion.Parse(older));
        Assert.True(AppVersion.Parse(older) < AppVersion.Parse(newer));
    }

    [Theory]
    [InlineData("1.2.3", "v1.2.3")]
    [InlineData("1.2.3+abc1234", "1.2.3")]
    [InlineData(" 1.2.3 ", "1.2.3")]
    public void Equivalent_spellings_compare_equal(string a, string b) =>
        Assert.Equal(0, AppVersion.Parse(a).CompareTo(AppVersion.Parse(b)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("dev")]
    public void Unknown_format_is_zero(string? text) =>
        Assert.Equal(new Version(0, 0), AppVersion.Parse(text).Core);
}
