using Jellyfin.Plugin.DubNotice.Services;
using Xunit;

namespace Jellyfin.Plugin.DubNotice.Tests;

public class LanguageNormalizerTests
{
    [Theory]
    [InlineData("de", "deu")]
    [InlineData("ger", "deu")]
    [InlineData("deu", "deu")]
    [InlineData("de-DE", "deu")]
    [InlineData("Deutsch", "deu")]
    [InlineData("ja", "jpn")]
    [InlineData("jpn", "jpn")]
    [InlineData("Japanese", "jpn")]
    [InlineData("en-US", "eng")]
    [InlineData("fre", "fra")]
    [InlineData("fra", "fra")]
    [InlineData("pt-BR", "por")]
    [InlineData("chi", "zho")]
    [InlineData("dut", "nld")]
    public void Normalize_MapsVariantsToCanonicalIso6392T(string input, string expected)
    {
        var result = LanguageNormalizer.Normalize(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ExtractLanguageFromStream_FallsBackToTitleWhenLanguageIsUndetermined()
    {
        var ignored = LanguageNormalizer.ParseIgnoredLanguages("und,zxx,mul,qaa");

        var code = LanguageNormalizer.ExtractLanguageFromStream("und", "German (AAC 5.1)", null, ignored);

        Assert.Equal("deu", code);
    }

    [Fact]
    public void ExtractLanguageFromStream_ReturnsNullWhenOnlyIgnoredCodePresent()
    {
        var ignored = LanguageNormalizer.ParseIgnoredLanguages("und,zxx,mul,qaa");

        var code = LanguageNormalizer.ExtractLanguageFromStream("und", "Stereo Track", null, ignored);

        Assert.Null(code);
    }

    [Theory]
    [InlineData("deu", "German")]
    [InlineData("jpn", "Japanese")]
    [InlineData("eng", "English")]
    [InlineData("fra", "French")]
    public void GetDisplayName_ReturnsExpectedEnglishName(string code, string expected)
    {
        Assert.Equal(expected, LanguageNormalizer.GetDisplayName(code));
    }

    [Theory]
    [InlineData("deu", "Deutsch")]
    [InlineData("eng", "Englisch")]
    [InlineData("jpn", "Japanisch")]
    [InlineData("fra", "Französisch")]
    [InlineData("spa", "Spanisch")]
    [InlineData("ita", "Italienisch")]
    public void GetDisplayName_WithGermanOverlay_ReturnsExpectedGermanName(string code, string expected)
    {
        Assert.Equal(expected, LanguageNormalizer.GetDisplayName(code, "German"));
    }
}
