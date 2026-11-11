using SailNexus.Models.Listings;
using SailNexus.Utilities;
using Xunit;

namespace SailNexus.Tests.Unit.Utilities;

[Trait("Category", "Unit")]
public class FixtureNameGeneratorTests
{

    [Fact]
    public void Slug_Null_ReturnsUnknown()
    {
        var actual = FixtureNameGenerator.Slug(null);
        Assert.True(
            actual == "unknown",
            $"Null input must collapse to the 'unknown' sentinel so fixture paths never contain a literal 'null' segment; got '{actual}'");
    }

    [Fact]
    public void Slug_Empty_ReturnsUnknown()
    {
        var actual = FixtureNameGenerator.Slug("  ");
        Assert.True(
            actual == "unknown",
            $"Whitespace-only input must collapse to 'unknown' (same contract as null), otherwise we'd persist empty path segments; got '{actual}'");
    }

    [Fact]
    public void Slug_Simple_Lowercased()
    {
        var actual = FixtureNameGenerator.Slug("Catalina");
        Assert.True(
            actual == "catalina",
            $"Slugs must be fully lowercased to keep fixture file paths case-insensitive across OSes; got '{actual}'");
    }

    [Fact]
    public void Slug_MultiWord_Hyphenated()
    {
        var actual = FixtureNameGenerator.Slug("Leonardo Yachts");
        Assert.True(
            actual == "leonardo-yachts",
            $"Internal whitespace must become a single hyphen so multi-word makes survive shell-quoting; got '{actual}'");
    }

    [Fact]
    public void Slug_Apostrophes_Stripped()
    {
        var actual = FixtureNameGenerator.Slug("O'Day");
        Assert.True(
            actual == "o-day",
            $"Apostrophes must be stripped (not kept, not turned into hyphens by themselves) — O'Day is a known make whose canonical slug is 'o-day'; got '{actual}'");
    }

    [Fact]
    public void Slug_Diacritics_Normalized()
    {
        var actual = FixtureNameGenerator.Slug("Bénétau");
        Assert.True(
            actual == "benetau",
            $"Diacritics must be NFD-stripped so unicode boat-builder names produce ASCII-only fixture paths; got '{actual}'");
    }

    [Fact]
    public void Slug_SpecialChars_Collapsed()
    {
        var actual = FixtureNameGenerator.Slug("Super  Maramu / 53!!");
        Assert.True(
            actual == "super-maramu-53",
            $"Runs of separators/punctuation must collapse to a single hyphen with no leading/trailing dash; got '{actual}'");
    }


    [Theory]
    [InlineData("https://www.yachtworld.com/yacht/1979-foo-39/", "yachtworld")]
    [InlineData("https://www.boattrader.com/boat/bar/", "boattrader")]
    [InlineData("https://www.sailboatlistings.com/view/1", "sailboatlistings")]
    [InlineData("https://sailboatdata.com/sailboat/catalina-42", "sailboatdata")]
    [InlineData("https://yachtworld.com/yacht/abc", "yachtworld")]
    [InlineData("https://m.yachtworld.com/yacht/abc", "yachtworld")]
    public void ResolveSite_KnownHosts_MapToFolderNames(string url, string expected)
    {
        var actual = FixtureNameGenerator.ResolveSite(url);
        Assert.True(
            actual == expected,
            $"Known host '{url}' must map to canonical folder name '{expected}' (www./m. subdomains stripped); got '{actual}'");
    }

    [Fact]
    public void ResolveSite_UnknownHost_FallsBackToFirstLabel()
    {
        var actual = FixtureNameGenerator.ResolveSite("https://www.example.com/foo");
        Assert.True(
            actual == "example",
            $"Unknown host should fall back to the second-level domain label so fixtures still group sensibly; got '{actual}'");
    }

    [Fact]
    public void ResolveSite_EmptyUrl_ReturnsUnknown()
    {
        var actual = FixtureNameGenerator.ResolveSite("");
        Assert.True(
            actual == "unknown",
            $"Empty URL must produce the 'unknown' sentinel rather than throwing or returning empty; got '{actual}'");
    }

    [Fact]
    public void ResolveSite_MalformedUrl_ReturnsUnknown()
    {
        var actual = FixtureNameGenerator.ResolveSite("not a url");
        Assert.True(
            actual == "unknown",
            $"Malformed URL input must degrade to 'unknown' (no exception, no partial parse); got '{actual}'");
    }


    private static BoatListing NewListing(
        int id,
        int? year,
        string make,
        string model,
        string sourceUrl)
        => new()
        {
            Id = id,
            Title = $"{year} {make} {model}",
            Source = "TestSource",
            Year = year,
            Make = make,
            Model = model,
            SourceUrl = sourceUrl
        };

    [Fact]
    public void Build_StandardListing_ProducesExpectedNameAndSite()
    {
        var listing = NewListing(
            12345,
            2021,
            "Leonardo Yachts",
            "Eagle 38",
            "https://www.yachtworld.com/yacht/2021-leonardo-yachts-eagle-38-10030796/");

        var (site, name) = FixtureNameGenerator.Build(listing);

        Assert.True(
            "yachtworld" == site,
            $"yachtworld.com host should map to 'yachtworld' folder, got '{site}'");
        Assert.True(
            "2021-leonardo-yachts-eagle-38-L12345" == name,
            $"Build should compose '{{year}}-{{make-slug}}-{{model-slug}}-L{{id}}', got '{name}'");
    }

    [Fact]
    public void Build_UnknownHost_FallsBackGracefully()
    {
        var listing = NewListing(7, 1998, "Catalina", "30", "https://www.example.com/listings/123");

        var (site, name) = FixtureNameGenerator.Build(listing);

        // Fallback takes the main domain label (second-to-last for multi-part hosts).
        Assert.True(
            "example" == site,
            $"Unknown host www.example.com should fall back to second-level label 'example', got '{site}'");
        Assert.True(
            "1998-catalina-30-L7" == name,
            $"Build should still compose canonical name on unknown host, got '{name}'");
    }

    [Fact]
    public void Build_NullYear_UsesPlaceholder()
    {
        var listing = NewListing(9, null, "Valiant", "40", "https://sailboatdata.com/sailboat/valiant-40");

        var (site, name) = FixtureNameGenerator.Build(listing);
        Assert.True(
            "sailboatdata" == site,
            $"sailboatdata.com host should map to 'sailboatdata' folder, got '{site}'");
        Assert.True(
            "unknown-year-valiant-40-L9" == name,
            $"Null Year should produce 'unknown-year' placeholder prefix, got '{name}'");
    }

    [Fact]
    public void Build_MakeModelWithApostropheAndUnicode_SluggedCleanly()
    {
        var listing = NewListing(42, 1985, "O'Day", "Bénétau 37", "https://www.yachtworld.com/yacht/foo");

        var (_, name) = FixtureNameGenerator.Build(listing);
        Assert.True(
            "1985-o-day-benetau-37-L42" == name,
            $"Apostrophes must be stripped (O'Day -> o-day) and diacritics normalized (Bénétau -> benetau), got '{name}'");
    }

    [Fact]
    public void Build_ListingWithoutId_Throws()
    {
        var listing = NewListing(0, 2000, "x", "y", "https://yachtworld.com/");
        var ex = Assert.Throws<ArgumentException>(() => FixtureNameGenerator.Build(listing));
        Assert.False(
            string.IsNullOrWhiteSpace(ex.Message),
            "ArgumentException for missing listing Id must carry an explanatory message so callers can fix the calling code rather than guess at the validation rule");
    }
}
