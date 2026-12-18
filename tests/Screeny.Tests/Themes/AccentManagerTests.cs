using System.Windows.Media;
using Screeny.Themes;

namespace Screeny.Tests.Themes;

public class AccentManagerTests
{
    [Fact]
    public void RegistryValueIsAbgr()
    {
        Assert.Equal(Color.FromRgb(0x4C, 0x4A, 0x48), AccentManager.FromRegistryValue(unchecked((int)0xFF484A4C)));
        Assert.Null(AccentManager.FromRegistryValue(null));
        Assert.Null(AccentManager.FromRegistryValue("blue"));
    }

    [Theory]
    [InlineData("#000000")]
    [InlineData("#4C4A48")]
    [InlineData("#107C10")]
    [InlineData("#0078D4")]
    [InlineData("#8764B8")]
    [InlineData("#FFB900")]
    [InlineData("#FFFFFF")]
    public void FittedAccentStandsOutOnTheToolbarAndKeepsWhiteTextReadable(string hex)
    {
        var accent = AccentManager.Fit((Color)ColorConverter.ConvertFromString(hex));
        double l = AccentManager.Luminance(accent), panel = AccentManager.Luminance(Color.FromRgb(0x29, 0x25, 0x24));
        Assert.True((l + 0.05) / (panel + 0.05) >= 2.95, $"toolbar contrast of {accent}");
        Assert.True(1.05 / (l + 0.05) >= 3.8, $"white text contrast of {accent}");
    }

    [Fact]
    public void GoodAccentIsNotChanged() => Assert.Equal(AccentManager.ScreenyBlue, AccentManager.Fit(AccentManager.ScreenyBlue));
}
