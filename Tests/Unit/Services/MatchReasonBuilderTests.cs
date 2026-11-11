using SailNexus.DTOs.Boats;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// Covers the deterministic match-reason rules: under-budget, feature flags, location
/// match, and the strong-semantic-match fallback when nothing else fires.
/// </summary>
public class MatchReasonBuilderTests
{
    private readonly MatchReasonBuilder _sut = new();

    [Fact]
    public void Annotate_UnderBudget_WhenPriceFarBelowMax()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, Price = 100000 }
        };
        var filters = new BoatListingSearchRequest { MaxPrice = 200000 };

        _sut.Annotate(results, filters, null);

        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Contains("Under budget"),
            $"Expected 'Under budget' reason when price=100000 is far below MaxPrice=200000; got: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_MatchesBudget_WhenPriceNearMax()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, Price = 195000 }
        };
        var filters = new BoatListingSearchRequest { MaxPrice = 200000 };

        _sut.Annotate(results, filters, null);

        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Contains("Matches budget"),
            $"Expected 'Matches budget' reason when price=195000 is within ~5% of MaxPrice=200000; got: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_NoBudgetReason_WhenPriceOverMax()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, Price = 250000 }
        };
        var filters = new BoatListingSearchRequest { MaxPrice = 200000 };

        _sut.Annotate(results, filters, null);

        var reasons = results[0].MatchReasons;
        Assert.False(
            reasons.Contains("Under budget"),
            $"Did not expect 'Under budget' when price=250000 exceeds MaxPrice=200000; got: [{string.Join(", ", reasons)}]");
        Assert.False(
            reasons.Contains("Matches budget"),
            $"Did not expect 'Matches budget' when price=250000 exceeds MaxPrice=200000; got: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_AppendsFeatureTagsFromLlm()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, Price = 100000 }
        };
        var filters = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter>
            {
                new() { Feature = "solar panels" },
                new() { Feature = "liveaboard" }
            }
        };

        _sut.Annotate(results, filters, llm);

        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Contains("Feature: solar panels"),
            $"Expected LLM-extracted 'solar panels' feature to be annotated; got: [{string.Join(", ", reasons)}]");
        Assert.True(
            reasons.Contains("Feature: liveaboard"),
            $"Expected LLM-extracted 'liveaboard' feature to be annotated; got: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_StrongSemanticMatch_WhenNoOtherReasons()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, SemanticSimilarity = 0.85m }
        };

        _sut.Annotate(results, new BoatListingSearchRequest(), null);

        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Count > 0,
            "Expected fallback reason when SemanticSimilarity=0.85 and no other rule fires, but MatchReasons was empty");
        Assert.StartsWith("Strong semantic match", reasons[0]);
    }

    [Fact]
    public void Annotate_LocationInState_WhenCardLocationIncludesRequestedState()
    {
        var results = new List<HybridSearchResultItem>
        {
            new() { BoatId = 1, Location = "Miami, Florida" }
        };
        var filters = new BoatListingSearchRequest { State = "Florida" };

        _sut.Annotate(results, filters, null);

        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Contains("In Florida"),
            $"Expected 'In Florida' reason when Location='Miami, Florida' substring-matches requested State='Florida'; got: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_CapsAtMaxReasonsPerResult()
    {
        // Stack up many reasons to confirm we don't flood the UI
        var results = new List<HybridSearchResultItem>
        {
            new()
            {
                BoatId = 1,
                Price = 100000,
                LengthOverall = 40,
                Year = 2000,
                Make = "Catalina",
                Location = "Miami, Florida",
                Condition = "Excellent"
            }
        };
        var filters = new BoatListingSearchRequest
        {
            MaxPrice = 200000,
            MinLength = 35,
            MaxLength = 45,
            MinYear = 1995,
            MaxYear = 2005,
            State = "Florida",
            Makes = new List<string> { "Catalina" },
            Conditions = new List<string> { "Excellent" }
        };
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter>
            {
                new() { Feature = "solar" },
                new() { Feature = "watermaker" },
                new() { Feature = "autopilot" }
            }
        };

        _sut.Annotate(results, filters, llm);

        // Max is 5 per the builder's MaxReasonsPerResult constant — even though this scenario
        // satisfies ~10 distinct rules (price, length, year, make, state, condition, 3 features…),
        // the builder must cap at 5 to avoid flooding the UI.
        var reasons = results[0].MatchReasons;
        Assert.True(
            reasons.Count <= 5,
            $"MatchReasons must be capped at MaxReasonsPerResult=5 to avoid UI flooding, but got {reasons.Count}: [{string.Join(", ", reasons)}]");
    }

    [Fact]
    public void Annotate_EmptyResults_DoesNotThrow()
    {
        var results = new List<HybridSearchResultItem>();
        _sut.Annotate(results, new BoatListingSearchRequest(), null);
        // Did not throw — that's the whole test
    }
}
