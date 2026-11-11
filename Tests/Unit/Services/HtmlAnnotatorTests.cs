using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.DTOs.Scrapers;
using SailNexus.Services.Extraction;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class ElementValueNormaliserTests
{
    [Theory]
    [InlineData("$174,900", "174900")]
    [InlineData("174,900", "174900")]
    [InlineData("174900", "174900")]
    [InlineData("46.17 ft", "46.17")]
    [InlineData("46.17'", "46.17")]
    [InlineData("Beneteau", "beneteau")]
    [InlineData("  Beneteau  ", "beneteau")]
    [InlineData("1959", "1959")]
    [InlineData("100 hp", "100")]
    [InlineData("&amp;", "&")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_CanonicalisesInputs(string? input, string expected)
    {
        var actual = ElementValueNormaliser.Normalize(input);
        Assert.True(
            actual == expected,
            $"Normalize({input ?? "<null>"}) should canonicalise to '{expected}' (currency stripped, units removed, lowercased, HTML-decoded), but produced '{actual}'.");
    }
}

public class HtmlAnnotatorTests
{
    private static HtmlAnnotator CreateSut() =>
        new(new MemoryCache(new MemoryCacheOptions()), NullLogger<HtmlAnnotator>.Instance);

    [Fact]
    public void Annotate_ReturnsOriginalHtml_WhenNoElements()
    {
        var sut = CreateSut();
        const string html = "<html><body><span>hi</span></body></html>";

        var result = sut.Annotate(1, html, new List<ExtractedElementDto>());

        Assert.True(
            result == html,
            $"With no extracted elements the annotator must return the input HTML byte-for-byte (no rewrite, no whitespace drift). Expected:\n{html}\nGot:\n{result}");
    }

    [Fact]
    public void Annotate_InjectsDataSdfiField_OnXPathMatch()
    {
        var sut = CreateSut();
        const string html = "<html><body><div><span class=\"price\">$174,900</span></div></body></html>";

        var result = sut.Annotate(1, html, new List<ExtractedElementDto>
        {
            new()
            {
                FieldName = "price",
                XPath = "//span[@class='price']",
                ExtractedValue = "174900",
                Confidence = 0.95
            }
        });

        Assert.True(
            result.Contains("data-sdfi-field=\"price\"", StringComparison.Ordinal),
            $"Direct XPath '//span[@class=\"price\"]' should mark the price span with data-sdfi-field=\"price\". Output:\n{result}");
    }

    [Fact]
    public void Annotate_InjectsViaNormalisedText_WhenLLMValueDiffersFromRenderedText()
    {
        var sut = CreateSut();
        // LLM extracted "174900" but the page shows "$174,900" — the classic
        // markdown↔HTML drift that used to fail every match.
        const string html = "<html><body><div><span class=\"price\">$174,900</span></div></body></html>";

        var result = sut.Annotate(2, html, new List<ExtractedElementDto>
        {
            new()
            {
                FieldName = "price",
                XPath = "",
                CssSelector = null,
                ExtractedValue = "174900",
                Confidence = 0.9
            }
        });

        Assert.True(
            result.Contains("data-sdfi-field=\"price\"", StringComparison.Ordinal),
            $"Normalised-text fallback should bridge the LLM value '174900' to the rendered '$174,900' and tag the price span. Output:\n{result}");
    }

    [Fact]
    public void Annotate_InjectsViaNormalisedText_ForLengthWithUnitDrift()
    {
        var sut = CreateSut();
        // Extracted "46.17 ft" vs rendered "46.17'"
        const string html = "<html><body><div><span>46.17'</span></div></body></html>";

        var result = sut.Annotate(3, html, new List<ExtractedElementDto>
        {
            new()
            {
                FieldName = "length_overall",
                ExtractedValue = "46.17 ft",
                Confidence = 0.9
            }
        });

        Assert.True(
            result.Contains("data-sdfi-field=\"length_overall\"", StringComparison.Ordinal),
            $"Unit drift ('46.17 ft' vs \"46.17'\") must be normalised so length_overall annotates the span. Output:\n{result}");
    }

    [Fact]
    public void Annotate_DoesNotReuseElement_AcrossFields()
    {
        var sut = CreateSut();
        const string html = "<html><body><span>Beneteau</span></body></html>";

        var result = sut.Annotate(4, html, new List<ExtractedElementDto>
        {
            new() { FieldName = "make", ExtractedValue = "Beneteau", Confidence = 0.95 },
            new() { FieldName = "manufacturer", ExtractedValue = "Beneteau", Confidence = 0.9 }
        });

        Assert.True(
            result.Contains("data-sdfi-field=\"make\"", StringComparison.Ordinal),
            $"First field 'make' should claim the only Beneteau span. Output:\n{result}");
        Assert.False(
            result.Contains("data-sdfi-field=\"manufacturer\"", StringComparison.Ordinal),
            $"A claimed element must not be reused for a second field — 'manufacturer' should not also be tagged on the same span. Output:\n{result}");
    }

    [Fact]
    public void Annotate_CacheHit_ReturnsIdenticalAnnotatedHtml()
    {
        var sut = CreateSut();
        const string html = "<html><body><span class=\"price\">$999</span></body></html>";
        var elements = new List<ExtractedElementDto>
        {
            new() { FieldName = "price", ExtractedValue = "999", Confidence = 0.9 }
        };

        var first = sut.Annotate(42, html, elements);
        var second = sut.Annotate(42, html, elements);

        Assert.True(
            first == second,
            $"Memory-cache hit on key 42 must return the exact same annotated string on subsequent calls (deterministic).\nFirst:\n{first}\nSecond:\n{second}");
        Assert.True(
            first.Contains("data-sdfi-field=\"price\"", StringComparison.Ordinal),
            $"Cached output must still carry the data-sdfi-field annotation produced on the first call. Output:\n{first}");
    }

    [Fact]
    public void Annotate_MarksFuzzyMatches_WithMatchAttribute()
    {
        var sut = CreateSut();
        // Value appears inside a longer string — contains match, not exact.
        const string html = "<html><body><span>The total price is $999 including tax</span></body></html>";

        var result = sut.Annotate(5, html, new List<ExtractedElementDto>
        {
            new() { FieldName = "price", ExtractedValue = "999", Confidence = 0.9 }
        });

        Assert.True(
            result.Contains("data-sdfi-field=\"price\"", StringComparison.Ordinal),
            $"Substring match ('999' inside a longer phrase) should still annotate the span with data-sdfi-field=\"price\". Output:\n{result}");
        Assert.True(
            result.Contains("data-sdfi-match=\"fuzzy\"", StringComparison.Ordinal),
            $"Substring (non-exact) matches must be marked data-sdfi-match=\"fuzzy\" so consumers can weight them lower than exact matches. Output:\n{result}");
    }

    [Fact]
    public void Annotate_IgnoresScriptAndStyleContent()
    {
        var sut = CreateSut();
        // The text "Beneteau" appears in both a <script> and a <span>. The
        // annotator must skip invisible content and target only the <span>.
        const string html = "<html><body><script>var x = 'Beneteau';</script><span>Beneteau</span></body></html>";

        var result = sut.Annotate(6, html, new List<ExtractedElementDto>
        {
            new() { FieldName = "make", ExtractedValue = "Beneteau", Confidence = 0.95 }
        });

        Assert.True(
            result.Contains("<span data-sdfi-field=\"make\"", StringComparison.Ordinal),
            $"Visible <span> containing 'Beneteau' must receive the data-sdfi-field=\"make\" annotation. Output:\n{result}");
        Assert.False(
            result.Contains("<script data-sdfi-field", StringComparison.Ordinal),
            $"<script> contents are invisible to users and must never be annotated, even when they textually contain the extracted value. Output:\n{result}");
    }
}
