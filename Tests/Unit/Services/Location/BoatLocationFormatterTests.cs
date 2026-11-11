using FluentAssertions;
using SailNexus.Models.Listings;
using SailNexus.Services.Location;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Location;

public class BoatLocationFormatterTests
{
    private static BoatListing MakeListing(
        string? city = null,
        string? state = null,
        string? country = null,
        Marina? marina = null) => new()
    {
        Title = "Test",
        SourceUrl = "https://example.com/x",
        Source = "test",
        City = city,
        State = state,
        Country = country,
        Marina = marina,
    };

    private static Marina MakeMarina(string? city = null, string? state = null) => new()
    {
        Name = "Test Marina",
        City = city,
        State = state,
    };

    [Fact]
    public void Format_NullListing_ReturnsNull()
    {
        BoatLocationFormatter.Format((BoatListing?)null).Should().BeNull();
    }

    [Fact]
    public void Format_EmptyListing_ReturnsNull()
    {
        BoatLocationFormatter.Format(MakeListing()).Should().BeNull();
    }

    [Fact]
    public void Format_OnlyCity_JoinsSinglePart()
    {
        BoatLocationFormatter.Format(MakeListing(city: "Boston")).Should().Be("Boston");
    }

    [Fact]
    public void Format_CityAndState_JoinsWithComma()
    {
        BoatLocationFormatter.Format(MakeListing(city: "Boston", state: "MA"))
            .Should().Be("Boston, MA");
    }

    [Fact]
    public void Format_CityStateCountry_JoinsAllThree()
    {
        BoatLocationFormatter.Format(MakeListing(city: "Boston", state: "MA", country: "USA"))
            .Should().Be("Boston, MA, USA");
    }

    [Fact]
    public void Format_WhitespaceParts_AreTreatedAsEmpty()
    {
        BoatLocationFormatter.Format(MakeListing(city: "  ", state: "MA", country: " "))
            .Should().Be("MA");
    }

    [Fact]
    public void Format_PartsAreTrimmed()
    {
        BoatLocationFormatter.Format(MakeListing(city: "  Boston  ", state: " MA "))
            .Should().Be("Boston, MA");
    }

    [Fact]
    public void Format_MarinaPreferredOverLegacyColumns()
    {
        var marina = MakeMarina(city: "Newport", state: "RI");
        var listing = MakeListing(city: "Boston", state: "MA", marina: marina);

        BoatLocationFormatter.Format(listing).Should().Be("Newport, RI",
            "Marina is the normalized source — when present and non-empty it must take precedence");
    }

    [Fact]
    public void Format_MarinaWithEmptyFields_FallsBackToLegacyColumns()
    {
        var marina = MakeMarina(city: null, state: null);
        var listing = MakeListing(city: "Boston", state: "MA", marina: marina);

        BoatLocationFormatter.Format(listing).Should().Be("Boston, MA",
            "an empty Marina record must fall through to the listing's legacy columns rather than yielding null");
    }

    [Fact]
    public void Format_MarinaWithCityOnly_UsesMarinaCity()
    {
        var marina = MakeMarina(city: "Newport");
        var listing = MakeListing(city: "Boston", state: "MA", marina: marina);

        BoatLocationFormatter.Format(listing).Should().Be("Newport");
    }

    [Fact]
    public void FormatStringOverload_NullParts_ReturnsNull()
    {
        BoatLocationFormatter.Format(null, null, null).Should().BeNull();
        BoatLocationFormatter.Format(null, null).Should().BeNull();
    }

    [Fact]
    public void FormatStringOverload_PassesThrough()
    {
        BoatLocationFormatter.Format("Boston", "MA").Should().Be("Boston, MA");
        BoatLocationFormatter.Format("Boston", "MA", "USA").Should().Be("Boston, MA, USA");
    }

    [Fact]
    public void Format_NeverReturnsCommaOnlyString()
    {
        // Regression: previous implementations returned ", , " when all fields
        // were null. Consumers rely on the null-or-non-empty contract.
        var listing = MakeListing(city: "", state: null, country: "  ");

        var result = BoatLocationFormatter.Format(listing);

        result.Should().BeNull("an all-empty input must yield null, not a separator-only string");
    }
}
