using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for BoatMatchingEngine - multi-stage boat matching with confidence scoring.
/// Pure logic tests - no database dependency. Boat data passed in as parameters.
/// </summary>
public class BoatMatchingEngineTests
{
    private readonly BoatMatchingEngine _sut;
    private readonly Mock<ILogger<BoatMatchingEngine>> _mockLogger;
    private readonly List<Boat> _seedBoats;

    public BoatMatchingEngineTests()
    {
        _mockLogger = new Mock<ILogger<BoatMatchingEngine>>();
        _sut = new BoatMatchingEngine(_mockLogger.Object);
        _seedBoats = CreateSeedBoats();
    }

    /// <summary>
    /// Creates a representative set of boats for test scenarios.
    /// </summary>
    private static List<Boat> CreateSeedBoats()
    {
        return new List<Boat>
        {
            new Boat
            {
                Id = 1,
                Make = "Catalina",
                Model = "34",
                LengthOverall = 34.0m,
                Beam = 11.75m,
                Draft = 5.58m,
                Displacement = 11950m,
                Builder = "Catalina Yachts",
                Designer = "Frank Butler",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                YearIntroduced = 1986,
                YearDiscontinued = 1994,
                DataQualityScore = 0.9m
            },
            new Boat
            {
                Id = 2,
                Make = "Beneteau",
                Model = "Oceanis 41",
                LengthOverall = 41.0m,
                Beam = 13.75m,
                Draft = 6.89m,
                Displacement = 19180m,
                Builder = "Beneteau",
                Designer = "Finot-Conq",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                YearIntroduced = 2012,
                DataQualityScore = 0.85m
            },
            new Boat
            {
                Id = 3,
                Make = "Hunter",
                Model = "376",
                LengthOverall = 37.5m,
                Beam = 12.5m,
                Builder = "Hunter Marine",
                Designer = "Glenn Henderson",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                YearIntroduced = 1996,
                YearDiscontinued = 2001,
                DataQualityScore = 0.8m
            },
            new Boat
            {
                Id = 4,
                Make = "J/Boats",
                Model = "J/35",
                LengthOverall = 35.5m,
                Beam = 11.58m,
                Draft = 6.25m,
                Builder = "J/Boats",
                Designer = "Rod Johnstone",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                YearIntroduced = 1983,
                DataQualityScore = 0.95m
            },
            new Boat
            {
                Id = 5,
                Make = "Island Packet",
                Model = "370",
                LengthOverall = 37.0m,
                Beam = 12.08m,
                Draft = 4.75m,
                Displacement = 21000m,
                Builder = "Island Packet Yachts",
                Designer = "Bob Johnson",
                HullMaterial = "Fiberglass",
                RigType = "Cutter",
                YearIntroduced = 2001,
                DataQualityScore = 0.88m
            },
            new Boat
            {
                Id = 6,
                Make = "Pearson",
                Model = "36",
                LengthOverall = 36.17m,
                Beam = 10.92m,
                Draft = 5.42m,
                Displacement = 14000m,
                Builder = "Pearson Yachts",
                Designer = "Sparkman & Stephens",
                HullMaterial = "Fiberglass",
                RigType = "Sloop",
                YearIntroduced = 1975,
                YearDiscontinued = 1980,
                DataQualityScore = 0.75m
            }
        };
    }

    /// <summary>
    /// Builds BoatMatchingCandidateData from the seed boats list,
    /// populating all candidate stages with the full list for convenience.
    /// </summary>
    private BoatMatchingCandidateData BuildCandidateData(IReadOnlyList<Boat>? boats = null)
    {
        var boatList = boats ?? _seedBoats;
        return new BoatMatchingCandidateData
        {
            ExactMatchBoats = boatList,
            FuzzyMatchBoats = boatList,
            DesignerMatchBoats = boatList,
            SpecificationMatchBoats = boatList
        };
    }

    #region Constructor Tests

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new BoatMatchingEngine(null!));
    }

    #endregion

    #region FindBestMatch Tests

    [Fact]
    public void FindBestMatch_ExactMatch_ReturnsHighConfidence()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Catalina", result.MatchedBoat!.Make);
        Assert.Equal("34", result.MatchedBoat.Model);
        Assert.True(result.ConfidenceScore >= 0.80m,
            $"Expected high confidence (>=0.80) for exact match, got {result.ConfidenceScore}");
        Assert.Equal(BoatMatchingMethod.ExactMatch, result.MatchMethod);
    }

    [Fact]
    public void FindBestMatch_FuzzyMatch_ReturnsModerateConfidence()
    {
        // Arrange - "Catalna" is a typo of "Catalina", model is exact
        var input = new BoatMatchingInput
        {
            Make = "Catalna",
            Model = "34",
            LengthOverall = 34.0m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Catalina", result.MatchedBoat!.Make);
        Assert.True(result.ConfidenceScore >= 0.30m,
            $"Expected at least minimum threshold confidence for fuzzy match, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_NoMatch_ReturnsNoMatchMethod()
    {
        // Arrange - completely unknown boat
        var input = new BoatMatchingInput
        {
            Make = "ZzzzUnknown",
            Model = "XYZ9999"
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        Assert.Null(result.MatchedBoat);
        Assert.Equal(BoatMatchingMethod.NoMatch, result.MatchMethod);
        Assert.Equal(0.0m, result.ConfidenceScore);
        Assert.True(result.RequiresManualReview, "Zero-confidence no-match results must be flagged for manual review");
    }

    [Fact]
    public void FindBestMatch_DesignerMatch_ReturnsDesignerMethod()
    {
        // Arrange - unknown make/model but matching designer with similar length
        var input = new BoatMatchingInput
        {
            Make = "UnknownYard",
            Model = "Custom36",
            Designer = "Sparkman & Stephens",
            LengthOverall = 36.17m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        // Should find the Pearson 36 via designer match or at least have it in candidates
        if (result.MatchedBoat != null)
        {
            Assert.Equal("Sparkman & Stephens", result.MatchedBoat.Designer);
        }
    }

    [Fact]
    public void FindBestMatch_NullMake_HandlesGracefully()
    {
        // Arrange - null make should not throw, just return no match
        // BoatMatchingInput requires Make, so use empty string to test normalization path
        var input = new BoatMatchingInput
        {
            Make = "",
            Model = "34"
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        // Assert - should not throw and should return a result
        Assert.NotNull(result);
    }

    [Fact]
    public void FindBestMatch_SetIsCustomBoatOnResult()
    {
        // Arrange - input with custom build indicators
        var input = new BoatMatchingInput
        {
            Make = "Custom",
            Model = "One-off 40",
            Description = "This is a one of a kind custom built yacht"
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        Assert.True(result.IsCustomBoat,
            "Expected IsCustomBoat to be true for input with custom build indicators");
    }

    [Fact]
    public void FindBestMatch_SpecificationMatch_WhenNoTextMatch()
    {
        // Arrange - gibberish make/model but matching specifications
        var input = new BoatMatchingInput
        {
            Make = "Zzz",
            Model = "Xxx",
            LengthOverall = 34.0m,
            Beam = 11.75m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        // May or may not find a match depending on spec scoring; just verify no crash
    }

    [Fact]
    public void FindBestMatch_WithAlternativeCandidates()
    {
        // Arrange - partial match that could match multiple boats
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        Assert.NotNull(result.AlternativeCandidates);
        // AlternativeCandidates may be empty if only one boat matches; just verify the list exists
    }

    [Fact]
    public void FindBestMatch_RequiresManualReview_WhenLowConfidence()
    {
        // Arrange - slightly off make/model to get below high confidence
        var input = new BoatMatchingInput
        {
            Make = "Huntr",
            Model = "376",
            LengthOverall = 37.5m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result);
        // If confidence < 0.80, RequiresManualReview should be true
        if (result.ConfidenceScore < 0.80m)
        {
            Assert.True(result.RequiresManualReview, $"Sub-0.80 confidence ({result.ConfidenceScore}) match must require manual review");
        }
    }

    #endregion

    #region FindExactMatches Tests

    [Fact]
    public void FindExactMatches_MatchingMakeModel_ReturnsCandidate()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        // Assert - Must contain at least the Catalina 34, but other boats may also
        // pass the minimum threshold via fuzzy name similarity scoring
        Assert.NotEmpty(candidates);
        Assert.Contains(candidates, c => c.Boat.Make == "Catalina" && c.Boat.Model == "34");
        Assert.All(candidates, c => Assert.Equal(BoatMatchingMethod.ExactMatch, c.MatchMethod));
    }

    [Fact]
    public void FindExactMatches_MatchingBuilder_ReturnsCandidate()
    {
        // Arrange - use Builder name instead of Make
        var input = new BoatMatchingInput
        {
            Make = "Catalina Yachts",
            Model = "34"
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        // Assert - should match because query checks builder similarity
        Assert.NotEmpty(candidates);
        Assert.Contains(candidates, c => c.Boat.Model == "34");
    }

    [Fact]
    public void FindExactMatches_NullMake_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "",
            Model = "34"
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindExactMatches_NullModel_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = ""
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindExactMatches_NoMatch_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "NonExistentMake",
            Model = "NonExistentModel"
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindExactMatches_ScoreBreakdownPopulated()
    {
        var input = new BoatMatchingInput
        {
            Make = "Beneteau",
            Model = "Oceanis 41",
            LengthOverall = 41.0m
        };

        var candidates = _sut.FindExactMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
        var match = candidates.First();
        Assert.Contains("MakeMatch", match.ScoreBreakdown.Keys);
        Assert.Contains("ModelMatch", match.ScoreBreakdown.Keys);
        Assert.Contains("LengthMatch", match.ScoreBreakdown.Keys);
        Assert.Equal(1.0m, match.ScoreBreakdown["MakeMatch"]);
        Assert.Equal(1.0m, match.ScoreBreakdown["ModelMatch"]);
    }

    #endregion

    #region FindFuzzyMatches Tests

    [Fact]
    public void FindFuzzyMatches_SimilarNames_ReturnsCandidates()
    {
        // Arrange - "Catalna" is close to "Catalina"
        var input = new BoatMatchingInput
        {
            Make = "Catalna",
            Model = "34",
            LengthOverall = 34.0m
        };

        var candidates = _sut.FindFuzzyMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
        Assert.All(candidates, c => Assert.Equal(BoatMatchingMethod.FuzzyMatch, c.MatchMethod));
    }

    [Fact]
    public void FindFuzzyMatches_ShortStrings_NoException()
    {
        // Arrange - very short strings should not crash the prefix substring logic
        var input = new BoatMatchingInput
        {
            Make = "AB",
            Model = "C"
        };

        // Act & Assert - should not throw
        var candidates = _sut.FindFuzzyMatches(input, _seedBoats);
        Assert.NotNull(candidates);
    }

    [Fact]
    public void FindFuzzyMatches_EmptyMake_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "",
            Model = "34"
        };

        var candidates = _sut.FindFuzzyMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindFuzzyMatches_CandidatesOrderedByConfidence()
    {
        // Arrange - "Hnter" is close to "Hunter"
        var input = new BoatMatchingInput
        {
            Make = "Hnter",
            Model = "376",
            LengthOverall = 37.5m
        };

        var candidates = _sut.FindFuzzyMatches(input, _seedBoats);

        if (candidates.Count > 1)
        {
            for (var i = 0; i < candidates.Count - 1; i++)
            {
                Assert.True(candidates[i].ConfidenceScore >= candidates[i + 1].ConfidenceScore,
                    "Candidates should be ordered by descending confidence score");
            }
        }
    }

    #endregion

    #region FindDesignerMatches Tests

    [Fact]
    public void FindDesignerMatches_MatchingDesigner_ReturnsCandidates()
    {
        // Arrange - exact designer match with matching length
        var input = new BoatMatchingInput
        {
            Make = "Unknown",
            Model = "Unknown",
            Designer = "Sparkman & Stephens",
            LengthOverall = 36.17m
        };

        var candidates = _sut.FindDesignerMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
        Assert.All(candidates, c =>
        {
            Assert.Equal(BoatMatchingMethod.DesignerMatch, c.MatchMethod);
            Assert.Contains("Designer match", c.MatchReason!);
        });
    }

    [Fact]
    public void FindDesignerMatches_NullDesigner_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Designer = null
        };

        var candidates = _sut.FindDesignerMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindDesignerMatches_EmptyDesigner_ReturnsEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Designer = "   "
        };

        var candidates = _sut.FindDesignerMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindDesignerMatches_PartialDesignerName_ReturnsCandidates()
    {
        // Arrange - partial match via Contains in query
        var input = new BoatMatchingInput
        {
            Make = "Unknown",
            Model = "Unknown",
            Designer = "Sparkman & Stephens",
            LengthOverall = 36.17m
        };

        var candidates = _sut.FindDesignerMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
    }

    [Fact]
    public void FindDesignerMatches_MismatchedLength_ReturnsEmpty()
    {
        // Arrange - designer matches but length is way off (requires >= 0.9 length score)
        var input = new BoatMatchingInput
        {
            Make = "Unknown",
            Model = "Unknown",
            Designer = "Sparkman & Stephens",
            LengthOverall = 60.0m // Pearson 36 is 36.17ft, 60ft is way off
        };

        var candidates = _sut.FindDesignerMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    #endregion

    #region FindSpecificationMatches Tests

    [Fact]
    public void FindSpecificationMatches_SimilarLength_ReturnsCandidates()
    {
        // Arrange - length within 5% tolerance of Catalina 34 (34.0ft)
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.1m // Within 5% of 34.0
        };

        var candidates = _sut.FindSpecificationMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
        Assert.All(candidates, c => Assert.Equal(BoatMatchingMethod.SpecificationMatch, c.MatchMethod));
    }

    [Fact]
    public void FindSpecificationMatches_NullLength_ReturnsEmpty()
    {
        // Arrange - no length means no spec matching
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = null
        };

        var candidates = _sut.FindSpecificationMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindSpecificationMatches_LengthOutOfTolerance_ReturnsEmpty()
    {
        // Arrange - length well outside 5% tolerance of any seeded boat
        var input = new BoatMatchingInput
        {
            Make = "Unknown",
            Model = "Unknown",
            LengthOverall = 100.0m // No seeded boats near 100ft
        };

        var candidates = _sut.FindSpecificationMatches(input, _seedBoats);

        Assert.Empty(candidates);
    }

    [Fact]
    public void FindSpecificationMatches_WithDisplacement_IncludesInScoring()
    {
        // Arrange - match by length and displacement
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m,
            Displacement = 11950m, // Exact match to seeded Catalina 34
            Beam = 11.75m
        };

        var candidates = _sut.FindSpecificationMatches(input, _seedBoats);

        Assert.NotEmpty(candidates);
        var match = candidates.First();
        Assert.Contains("DisplacementMatch", match.ScoreBreakdown.Keys);
    }

    #endregion

    #region CalculateConfidenceScore Tests

    [Fact]
    public void CalculateConfidenceScore_IdenticalInput_ReturnsHighScore()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m,
            Beam = 11.75m,
            Designer = "Frank Butler",
            Year = 1990
        };

        var candidate = new Boat
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m,
            Beam = 11.75m,
            Designer = "Frank Butler",
            YearIntroduced = 1986,
            YearDiscontinued = 1994
        };

        var score = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.ExactMatch);

        Assert.True(score >= 0.90m,
            $"Expected high score (>=0.90) for identical input, got {score}");
    }

    [Fact]
    public void CalculateConfidenceScore_DifferentInput_ReturnsLowScore()
    {
        var input = new BoatMatchingInput
        {
            Make = "Beneteau",
            Model = "Oceanis 50",
            LengthOverall = 50.0m
        };

        var candidate = new Boat
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = 34.0m
        };

        var score = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.ExactMatch);

        Assert.True(score < 0.50m,
            $"Expected low score (<0.50) for completely different boats, got {score}");
    }

    [Fact]
    public void CalculateConfidenceScore_ExactMatchMethod_UsesCorrectWeights()
    {
        // Arrange - matching make/model with no length
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34"
        };

        var candidate = new Boat
        {
            Make = "Catalina",
            Model = "34"
        };

        var score = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.ExactMatch);

        // Assert - with identical Make (0.4 weight) and Model (0.4 weight), score should be high
        Assert.True(score >= 0.70m,
            $"Expected score >= 0.70 for exact make/model match, got {score}");
    }

    [Fact]
    public void CalculateConfidenceScore_DesignerMatchMethod_WeightsDesignerHighly()
    {
        // Arrange - different make/model but same designer
        var input = new BoatMatchingInput
        {
            Make = "Unknown",
            Model = "Custom",
            Designer = "Robert Perry",
            LengthOverall = 40.0m,
            Beam = 12.0m
        };

        var candidate = new Boat
        {
            Make = "Valiant",
            Model = "40",
            Designer = "Robert Perry",
            LengthOverall = 40.0m,
            Beam = 12.5m
        };

        var scoreDesigner = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.DesignerMatch);
        var scoreExact = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.ExactMatch);

        // Assert - designer match method should weight designer similarity higher
        Assert.True(scoreDesigner >= scoreExact,
            $"Designer match ({scoreDesigner}) should score higher than exact match ({scoreExact}) " +
            "when designer matches but make/model differs");
    }

    [Fact]
    public void CalculateConfidenceScore_NullLengthOnBothSides_StillCalculates()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = null
        };

        var candidate = new Boat
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = null
        };

        var score = _sut.CalculateConfidenceScore(input, candidate, BoatMatchingMethod.ExactMatch);

        // Assert - should still return a valid score based on make/model
        Assert.True(score > 0.0m, $"Expected non-zero score even without length data, got {score}");
    }

    #endregion

    #region BuildNewBoat Tests

    [Fact]
    public void BuildNewBoat_ValidInput_CreatesBoat()
    {
        var input = new BoatMatchingInput
        {
            Make = "Hallberg-Rassy",
            Model = "37",
            LengthOverall = 37.0m,
            Beam = 11.5m,
            Draft = 5.9m,
            Displacement = 16500m,
            Designer = "German Frers",
            Builder = "Hallberg-Rassy",
            HullMaterial = "Fiberglass",
            RigType = "Sloop",
            Source = "TestSource",
            SourceUrl = "https://example.com/test"
        };

        var boat = _sut.BuildNewBoat(input, 0.7m);

        Assert.NotNull(boat);
        Assert.Equal("Hallberg-Rassy", boat.Make);
        Assert.Equal("37", boat.Model);
        Assert.Equal(37.0m, boat.LengthOverall);
        Assert.Equal("German Frers", boat.Designer);
        Assert.Equal(0.7m, boat.DataQualityScore);
    }

    [Fact]
    public void BuildNewBoat_NullBuilder_DefaultsToMake()
    {
        var input = new BoatMatchingInput
        {
            Make = "Tartan",
            Model = "27",
            Builder = null
        };

        var boat = _sut.BuildNewBoat(input);

        Assert.NotNull(boat);
        Assert.Equal("Tartan", boat.Builder);
    }

    [Fact]
    public void BuildNewBoat_FiberglassHullMaterial_DoesNotInferHullType()
    {
        // Arrange - hull type cannot be inferred from hull material
        var input = new BoatMatchingInput
        {
            Make = "Bristol",
            Model = "29.9",
            HullMaterial = "Fiberglass"
        };

        var boat = _sut.BuildNewBoat(input);

        Assert.NotNull(boat);
        Assert.Null(boat.HullType);
    }

    [Fact]
    public void BuildNewBoat_DefaultQualityScore()
    {
        var input = new BoatMatchingInput
        {
            Make = "Hinckley",
            Model = "Bermuda 40"
        };

        var boat = _sut.BuildNewBoat(input);

        Assert.NotNull(boat);
        Assert.Equal(0.6m, boat.DataQualityScore);
    }

    #endregion

    #region IsLikelyCustomBoat Tests

    [Fact]
    public void IsLikelyCustomBoat_CustomIndicators_ReturnsTrue()
    {
        // Arrange - text contains "one of a kind"
        var input = new BoatMatchingInput
        {
            Make = "Custom",
            Model = "40",
            Description = "This is a one of a kind vessel built to owner's specifications"
        };

        var result = _sut.IsLikelyCustomBoat(input);

        Assert.True(result, "Description containing 'one of a kind' should be classified as custom");
    }

    [Fact]
    public void IsLikelyCustomBoat_ProductionIndicators_ReturnsFalse()
    {
        // Arrange - text contains production indicators, no custom indicators
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Description = "Production model year 1990 with standard factory equipment and hull number 1234"
        };

        var result = _sut.IsLikelyCustomBoat(input);

        Assert.False(result, "Production-only indicators with no custom signals should not be classified as custom");
    }

    [Fact]
    public void IsLikelyCustomBoat_PrototypeInMake_ReturnsTrue()
    {
        var input = new BoatMatchingInput
        {
            Make = "Prototype",
            Model = "Racer 30"
        };

        var result = _sut.IsLikelyCustomBoat(input);

        Assert.True(result, "Make of 'Prototype' should be classified as custom regardless of model");
    }

    [Fact]
    public void IsLikelyCustomBoat_SemiCustomInDescription_ReturnsTrue()
    {
        var input = new BoatMatchingInput
        {
            Make = "Swan",
            Model = "65",
            Description = "This is a semi-custom build with special modifications"
        };

        var result = _sut.IsLikelyCustomBoat(input);

        Assert.True(result, "Description containing 'semi-custom' should be classified as custom");
    }

    [Fact]
    public void IsLikelyCustomBoat_NullDescription_HandlesGracefully()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Description = null
        };

        // Act - should not throw
        var result = _sut.IsLikelyCustomBoat(input);

        // Assert - standard production boat name, no custom indicators
        Assert.False(result, "Standard production make/model with null description must not be classified as custom");
    }

    [Fact]
    public void IsLikelyCustomBoat_MoreProductionThanCustomIndicators_ReturnsFalse()
    {
        // Arrange - has both but production indicators outnumber custom
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Description = "Production factory model year standard hull number"
        };

        var result = _sut.IsLikelyCustomBoat(input);

        Assert.False(result, "When production indicators outweigh custom indicators the boat should not be classified as custom");
    }

    #endregion

    #region NormalizeBoatData Tests

    [Fact]
    public void NormalizeBoatData_NormalizesFields()
    {
        var input = new BoatMatchingInput
        {
            Make = "catalina yachts",
            Model = "34 mk ii",
            HullMaterial = "frp",
            RigType = "slp",
            Year = 1990,
            LengthOverall = 34.0m,
            Description = "Great sailboat"
        };

        var normalized = _sut.NormalizeBoatData(input);

        Assert.Equal("Catalina", normalized.Make);
        Assert.Equal("34 MkII", normalized.Model);
        Assert.Equal("Fiberglass", normalized.HullMaterial);
        Assert.Equal("Sloop", normalized.RigType);
        Assert.Equal(1990, normalized.Year);
        Assert.Equal(34.0m, normalized.LengthOverall);
    }

    [Fact]
    public void NormalizeBoatData_PreservesOriginalValues()
    {
        var input = new BoatMatchingInput
        {
            Make = "beneteaux",
            Model = "Oceanis 41"
        };

        var normalized = _sut.NormalizeBoatData(input);

        Assert.Equal("beneteaux", normalized.OriginalMake);
        Assert.Equal("Oceanis 41", normalized.OriginalModel);
        Assert.Equal("Beneteau", normalized.Make);
    }

    [Fact]
    public void NormalizeBoatData_ExtractsDesignerFromDescription()
    {
        var input = new BoatMatchingInput
        {
            Make = "SomeMake",
            Model = "SomeModel",
            Designer = null,
            Description = "Designed by Robert Perry, this beautiful cruiser..."
        };

        var normalized = _sut.NormalizeBoatData(input);

        Assert.Equal("Robert Perry", normalized.Designer);
    }

    [Fact]
    public void NormalizeBoatData_NullMake_NormalizesToEmpty()
    {
        var input = new BoatMatchingInput
        {
            Make = null!,
            Model = "34"
        };

        var normalized = _sut.NormalizeBoatData(input);

        Assert.Equal("", normalized.Make);
    }

    [Fact]
    public void NormalizeBoatData_PreservesExplicitDesigner()
    {
        // Arrange - when designer is already set, should not be overwritten by description extraction
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            Designer = "Frank Butler",
            Description = "Designed by Robert Perry" // Different designer in description
        };

        var normalized = _sut.NormalizeBoatData(input);

        // Assert - the explicitly provided designer takes precedence
        // because the code only extracts from description when Designer is null
        Assert.Equal("Frank Butler", normalized.Designer);
    }

    [Fact]
    public void NormalizeBoatData_ExtractsLengthFromDescription_WhenNotProvided()
    {
        var input = new BoatMatchingInput
        {
            Make = "Catalina",
            Model = "34",
            LengthOverall = null,
            Description = "34 ft sailboat in great condition"
        };

        var normalized = _sut.NormalizeBoatData(input);

        Assert.NotNull(normalized.LengthOverall);
        Assert.Equal(34.0m, normalized.LengthOverall);
    }

    #endregion

    #region Seeder Linking Scenario Tests

    /// <summary>
    /// Tests matching scenarios that arise when BoatSeeder.LinkUnlinkedListingsAsync
    /// tries to link marketplace listings to sailboatdata.com boat model specs.
    /// These cover real-world make/model variations between listing data and canonical spec data.
    /// </summary>

    [Fact]
    public void FindBestMatch_SeederScenario_BeneteauOceanis400_ExactMatch()
    {
        // Arrange - Listing says "Beneteau" / "Oceanis 400", model says "Beneteau" / "Oceanis 400"
        var scenarioBoat = new Boat
        {
            Id = 100, Make = "Beneteau", Model = "Oceanis 400",
            LengthOverall = 40.00m, Beam = 12.83m, Draft = 5.42m,
            Displacement = 19183m, Builder = "Beneteau",
            Designer = "Group Finot", HullMaterial = "Fiberglass",
            RigType = "Masthead Sloop", YearIntroduced = 1991, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "Beneteau", Model = "Oceanis 400",
            LengthOverall = 40m, Beam = 13m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Oceanis 400", result.MatchedBoat!.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7 for exact match, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_S2_79_ExactMatch()
    {
        // Arrange - Listing says "S2" / "7.9", model says "S2" / "7.9"
        var scenarioBoat = new Boat
        {
            Id = 101, Make = "S2", Model = "7.9",
            LengthOverall = 25.92m, Beam = 9.00m, Draft = 5.00m,
            Displacement = 4250m, Builder = "S2 Yachts",
            Designer = "Graham & Schlageter", HullMaterial = "Fiberglass",
            RigType = "Fractional Sloop", YearIntroduced = 1981, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "S2", Model = "7.9",
            LengthOverall = 25.9m, Beam = 8.9m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("7.9", result.MatchedBoat!.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7 for exact match, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_FastPassage39_ExactMatch()
    {
        // Arrange - Listing says "Fast Passage" / "39", model says "Fast Passage" / "39"
        var scenarioBoat = new Boat
        {
            Id = 102, Make = "Fast Passage", Model = "39",
            LengthOverall = 39.50m, Beam = 11.83m, Draft = 5.50m,
            Displacement = 21000m, Builder = "Philbrooks Shipyard (CAN) /Tollycraft",
            Designer = "William Garden", HullMaterial = "Fiberglass",
            RigType = "Cutter", YearIntroduced = 1976, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "Fast Passage", Model = "39",
            LengthOverall = 39m, Beam = 12m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Fast Passage", result.MatchedBoat!.Make);
        Assert.Equal("39", result.MatchedBoat.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_AmelSuperMaramu_FuzzyModelMatch()
    {
        // Arrange - Listing says "Amel" / "Super Maramu 53", model says "Amel" / "Super Maramu"
        // The "53" suffix in the listing model should still fuzzy-match "Super Maramu"
        var scenarioBoat = new Boat
        {
            Id = 103, Make = "Amel", Model = "Super Maramu",
            LengthOverall = 52.49m, Beam = 15.09m, Draft = 6.73m,
            Displacement = 35274m, Builder = "Amel (FRA)",
            Designer = "Henry Amel & J. Carteau", HullMaterial = "Fiberglass",
            RigType = "Masthead Ketch", YearIntroduced = 1989, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "Amel", Model = "Super Maramu 53",
            LengthOverall = 52.42m, Beam = 15.08m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Amel", result.MatchedBoat!.Make);
        Assert.Equal("Super Maramu", result.MatchedBoat.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7 for fuzzy model match with same make, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_PrecisionP165_FuzzyModelMatch()
    {
        // Arrange - Listing says "Precision" / "P165", model says "Precision" / "165"
        // The "P" prefix should still fuzzy-match via numeric similarity
        var scenarioBoat = new Boat
        {
            Id = 104, Make = "Precision", Model = "165",
            LengthOverall = 16.42m, Beam = 7.16m, Draft = 1.75m,
            Displacement = 750m, Builder = "Precision Boat Works (USA)",
            Designer = "Jim Taylor", HullMaterial = "Fiberglass",
            RigType = "Fractional Sloop", YearIntroduced = 1995, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "Precision", Model = "P165",
            LengthOverall = 16m, Beam = 7.17m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Precision", result.MatchedBoat!.Make);
        Assert.Equal("165", result.MatchedBoat.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7 for numeric model match with same make, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_CatalinaYachts42MkII_AliasMatch()
    {
        // Arrange - Listing says "Catalina Yachts" / "42 Mk II", model says "Catalina" / "42"
        // "Catalina Yachts" -> "Catalina" via MakeAliases, "42 Mk II" fuzzy-matches "42"
        var scenarioBoat = new Boat
        {
            Id = 105, Make = "Catalina", Model = "42",
            LengthOverall = 41.86m, Beam = 13.83m, Draft = 6.0m,
            Displacement = 20500m, Builder = "Catalina Yachts (USA)",
            Designer = "Nelson/Marek / Catalina", HullMaterial = "Fiberglass",
            RigType = "Masthead Sloop", YearIntroduced = 1989, DataQualityScore = 0.85m
        };
        var allBoats = _seedBoats.Concat(new[] { scenarioBoat }).ToList();

        var input = new BoatMatchingInput
        {
            Make = "Catalina Yachts", Model = "42 Mk II",
            LengthOverall = 42m, Beam = 13.83m
        };
        var candidateData = BuildCandidateData(allBoats);

        var result = _sut.FindBestMatch(input, candidateData);

        Assert.NotNull(result.MatchedBoat);
        Assert.Equal("Catalina", result.MatchedBoat!.Make);
        Assert.Equal("42", result.MatchedBoat.Model);
        Assert.True(result.ConfidenceScore >= 0.7m,
            $"Expected confidence >= 0.7 for alias + fuzzy model match, got {result.ConfidenceScore}");
    }

    [Fact]
    public void FindBestMatch_SeederScenario_HunterFisher_NoMatch()
    {
        // Arrange - Hunter Fisher is not on sailboatdata.com, so no boat model exists
        // Should return no match (only Hunter 376 exists from seed boats)
        var input = new BoatMatchingInput
        {
            Make = "Hunter", Model = "Fisher",
            LengthOverall = 26m
        };
        var candidateData = BuildCandidateData();

        var result = _sut.FindBestMatch(input, candidateData);

        // Assert - should NOT match Hunter 376 because "Fisher" is very different from "376"
        if (result.MatchedBoat != null)
        {
            // If it did match something, confidence should be below the 0.7 linking threshold
            Assert.True(result.ConfidenceScore < 0.7m,
                $"Expected confidence < 0.7 for Hunter Fisher vs Hunter 376, got {result.ConfidenceScore}");
        }
    }

    #endregion
}
