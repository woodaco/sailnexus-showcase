using FluentAssertions;
using SailNexus.Services.Extraction;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Extraction;

public class ElementValueNormaliserTests
{
    [Fact]
    public void Normalize_Null_ReturnsEmpty()
    {
        ElementValueNormaliser.Normalize(null).Should().BeEmpty();
    }

    [Fact]
    public void Normalize_EmptyString_ReturnsEmpty()
    {
        ElementValueNormaliser.Normalize("").Should().BeEmpty();
    }

    [Fact]
    public void Normalize_WhitespaceOnly_ReturnsEmpty()
    {
        ElementValueNormaliser.Normalize("   \t  ").Should().BeEmpty();
    }

    [Theory]
    [InlineData("$174,900", "174900")]
    [InlineData("174,900", "174900")]
    [InlineData("$174900", "174900")]
    [InlineData("€174,900", "174900")]
    [InlineData("£174,900", "174900")]
    [InlineData("¥174,900", "174900")]
    public void Normalize_StripsCurrencyAndDigitGroupSeparators(string raw, string expected)
    {
        ElementValueNormaliser.Normalize(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData("46.17 ft", "46.17")]
    [InlineData("46.17 feet", "46.17")]
    [InlineData("46.17 foot", "46.17")]
    [InlineData("14 m", "14")]
    [InlineData("14 meters", "14")]
    [InlineData("14 metres", "14")]
    [InlineData("85 hp", "85")]
    [InlineData("85 kw", "85")]
    [InlineData("85 lbs", "85")]
    [InlineData("85 lb", "85")]
    [InlineData("85 kg", "85")]
    public void Normalize_StripsCommonUnitSuffixes(string raw, string expected)
    {
        ElementValueNormaliser.Normalize(raw).Should().Be(expected);
    }

    [Fact]
    public void Normalize_LowercasesText()
    {
        ElementValueNormaliser.Normalize("Yanmar Diesel").Should().Be("yanmardiesel");
    }

    [Fact]
    public void Normalize_DecodesHtmlEntities()
    {
        // &nbsp; → space → stripped; & → '&' literal preserved (no &-strip rule)
        ElementValueNormaliser.Normalize("Sloop&nbsp;Rigged").Should().Be("slooprigged");
    }

    [Fact]
    public void Normalize_StripsApostrophesUsedAsFootMarks()
    {
        // 46.17' should normalise the same way as "46.17 ft"
        ElementValueNormaliser.Normalize("46.17'").Should().Be("46.17");
    }

    [Fact]
    public void Normalize_StripsUnderscoreAndSpaceSeparators()
    {
        ElementValueNormaliser.Normalize("foo_bar baz").Should().Be("foobarbaz");
    }

    [Fact]
    public void Normalize_PercentSign_PreservedDespiteUnitListInclusion()
    {
        // The unit-suffix regex includes `%` but the `\b` word-boundary anchors
        // never match around a non-word character — so in practice "12 %"
        // strips the space (punctuation rule) and leaves the percent. Document
        // that quirk so future maintainers don't expect "%" stripping.
        ElementValueNormaliser.Normalize("12 %").Should().Be("12%");
    }

    [Fact]
    public void Normalize_PreservesDecimalPointInsideValue()
    {
        ElementValueNormaliser.Normalize("$1,234.56").Should().Be("1234.56");
    }

    [Fact]
    public void Normalize_UnitSuffix_RequiresWordBoundary()
    {
        // "kw" inside "kwik" must NOT be stripped — it's not a standalone unit
        ElementValueNormaliser.Normalize("kwik").Should().Be("kwik");
        // but "85 kw" stripped correctly
        ElementValueNormaliser.Normalize("85 kw").Should().Be("85");
    }

    [Fact]
    public void Normalize_LlmAndHtmlVariantsCanonicalise_ToSameOutput()
    {
        // Critical contract: LLM-extracted "174900" must canonicalise the same
        // as rendered HTML "$174,900" so fuzzy match succeeds.
        var fromLlm = ElementValueNormaliser.Normalize("174900");
        var fromHtml = ElementValueNormaliser.Normalize("$174,900");
        fromLlm.Should().Be(fromHtml).And.Be("174900");
    }

    [Fact]
    public void Normalize_FtAndFootMark_CanonicaliseToSameOutput()
    {
        var withFt = ElementValueNormaliser.Normalize("46.17 ft");
        var withFootMark = ElementValueNormaliser.Normalize("46.17'");
        withFt.Should().Be(withFootMark).And.Be("46.17");
    }

    [Fact]
    public void Normalize_TrimsLeadingAndTrailingWhitespace()
    {
        ElementValueNormaliser.Normalize("  hello  ").Should().Be("hello");
    }
}
