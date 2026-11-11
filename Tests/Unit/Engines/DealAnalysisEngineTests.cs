using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Market;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Services.Market;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for DealAnalysisEngine - calculates deal scores and generates analysis.
/// CalculateDealScore is pure business logic, GenerateDealAnalysisAsync uses LLM.
/// </summary>
public class DealAnalysisEngineTests : TestBase
{
    private readonly DealAnalysisEngine _sut;
    private readonly Mock<ILLMEngine> _mockLlmEngine;
    private readonly Mock<ILogger<DealAnalysisEngine>> _mockLogger;
    private readonly SailboatNexusContext _context;

    public DealAnalysisEngineTests()
    {
        _mockLlmEngine = new Mock<ILLMEngine>();
        _mockLogger = CreateMockLogger<DealAnalysisEngine>();
        var mockEnv = new Mock<IHostEnvironment>();
        mockEnv.Setup(e => e.EnvironmentName).Returns("Testing");
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"DealAnalysisEngineTests_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);
        var cache = new MemoryCache(new MemoryCacheOptions());
        _sut = new DealAnalysisEngine(_mockLlmEngine.Object, _context, mockEnv.Object, cache, _mockLogger.Object);
    }

    #region CalculateDealScore - Input Validation

    [Fact]
    public void CalculateDealScore_NullBoat_ThrowsArgumentNullException()
    {
        BoatListing? boat = null;

        var ex = Assert.Throws<ArgumentNullException>(() => _sut.CalculateDealScore(boat!));
        Assert.Equal("boat", ex.ParamName);
    }

    #endregion

    #region CalculateDealScore - Base Score

    [Fact]
    public void CalculateDealScore_DefaultBoat_ReturnsBaseScore50()
    {
        // Arrange - Minimal boat with no scoring factors: 25-year-old (no age modifier),
        // no length (no price/ft calc), no equipment, no BlueWater, no price history
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base score of 50 with no modifiers
        Assert.Equal(50m, score);
    }

    #endregion

    #region CalculateDealScore - Price Per Foot

    [Fact]
    public void CalculateDealScore_LowPricePerFoot_AddsBonus20()
    {
        // Arrange - $40,000 for 40ft = $1,000/ft (< $5,000 threshold => +20)
        // Use 25-year age to isolate price/ft scoring
        var boat = CreateTestBoatListing(price: 40000, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 20 (low price/ft) = 70
        Assert.Equal(70m, score);
    }

    [Fact]
    public void CalculateDealScore_MediumPricePerFoot_AddsBonus10()
    {
        // Arrange - $280,000 for 40ft = $7,000/ft (>= $5,000 and < $8,000 => +10)
        var boat = CreateTestBoatListing(price: 280000, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 10 (medium price/ft) = 60
        Assert.Equal(60m, score);
    }

    [Fact]
    public void CalculateDealScore_HighPricePerFoot_SubtractsPoints()
    {
        // Arrange - $640,000 for 40ft = $16,000/ft (> $15,000 => -10)
        var boat = CreateTestBoatListing(price: 640000, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 - 10 (high price/ft) = 40
        Assert.Equal(40m, score);
    }

    [Fact]
    public void CalculateDealScore_ZeroPrice_SkipsPricePerFoot()
    {
        // Arrange - Zero price means the price > 0 guard fails, so no price/ft calculation
        var boat = CreateTestBoatListing(price: 0, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Just base score, price/ft skipped
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NullLengthOverall_SkipsPricePerFoot()
    {
        // Arrange - Null length means LengthOverall > 0 guard fails, so no price/ft
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Just base score, price/ft skipped
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_ZeroLengthOverall_SkipsPricePerFoot()
    {
        // Arrange - Zero length means LengthOverall > 0 guard fails
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: 0);

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NegativePrice_SkipsPricePerFoot()
    {
        // Arrange - Negative price means price > 0 guard fails
        var boat = CreateTestBoatListing(price: -50000, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_PricePerFootBetween8000And15000_NoModifier()
    {
        // Arrange - $400,000 for 40ft = $10,000/ft (not < 5000, not < 8000, not > 15000)
        var boat = CreateTestBoatListing(price: 400000, year: DateTime.Now.Year - 25, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 with no price/ft modifier
        Assert.Equal(50m, score);
    }

    #endregion

    #region CalculateDealScore - Age Scoring

    [Fact]
    public void CalculateDealScore_YoungBoat_AddsBonus15()
    {
        // Arrange - 5 year old boat: age = 5, which is >= 0 and < 10 => +15
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 5, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 15 (young boat bonus) = 65
        Assert.Equal(65m, score);
    }

    [Fact]
    public void CalculateDealScore_MiddleAgedBoat_AddsBonus5()
    {
        // Arrange - 15 year old boat: age = 15, which is >= 10 and < 20 => +5
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 15, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 5 (middle-aged bonus) = 55
        Assert.Equal(55m, score);
    }

    [Fact]
    public void CalculateDealScore_OldBoat_SubtractsPoints()
    {
        // Arrange - 35 year old boat: age = 35, which is > 30 => -10
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 35, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 - 10 (old boat penalty) = 40
        Assert.Equal(40m, score);
    }

    [Fact]
    public void CalculateDealScore_FutureYear_NoBonus()
    {
        // Arrange - Future year 2030: age would be negative (< 0), so no bonus/penalty
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year + 5, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50, future years (age < 0) get no bonus/penalty
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NullYear_SkipsAgeScoring()
    {
        // Arrange - Null year means age scoring is entirely skipped
        var boat = CreateTestBoatListingWithNullYear(price: 100000, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Just base score with no age modifier
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_BoatExactly10Years_GetsModerateBonusNotYoung()
    {
        // Arrange - Exactly 10 years: age = 10, which is NOT < 10, falls into 10-20 range
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 10, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 5 (10-20 range) = 55, NOT 65
        Assert.Equal(55m, score);
    }

    [Fact]
    public void CalculateDealScore_BoatExactly20Years_NoAgeModifier()
    {
        // Arrange - Exactly 20 years: age = 20, NOT < 20 and NOT > 30 => no modifier
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 20, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_BoatExactly30Years_NoAgeModifier()
    {
        // Arrange - Exactly 30 years: age = 30, NOT > 30 => no modifier
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 30, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 (30 is NOT > 30)
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_BoatExactly31Years_GetsPenalty()
    {
        // Arrange - 31 years: age = 31, which IS > 30 => -10
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 31, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 - 10 = 40
        Assert.Equal(40m, score);
    }

    [Fact]
    public void CalculateDealScore_BrandNewBoat_Age0_GetsYoungBonus()
    {
        // Arrange - Current year boat: age = 0, which is >= 0 and < 10 => +15
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year, lengthOverall: null);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 15 = 65
        Assert.Equal(65m, score);
    }

    #endregion

    #region CalculateDealScore - BlueWater Rating

    [Fact]
    public void CalculateDealScore_BlueWaterRating_AddsClampedBonus()
    {
        // Arrange - BlueWater score of 80: (80/100)*15 = 12 points
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 80 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 12 = 62
        Assert.Equal(62m, score);
    }

    [Fact]
    public void CalculateDealScore_BlueWaterRatingOver100_ClampedTo15Max()
    {
        // Arrange - BlueWater score of 150: clamped to 100, so (100/100)*15 = 15 max
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 150 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 15 (max from clamped rating) = 65
        Assert.Equal(65m, score);
    }

    [Fact]
    public void CalculateDealScore_BlueWaterRating100_AddsExactly15()
    {
        // Arrange - BlueWater score of 100: (100/100)*15 = 15
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 100 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 15 = 65
        Assert.Equal(65m, score);
    }

    [Fact]
    public void CalculateDealScore_BlueWaterRating50_Adds7Point5()
    {
        // Arrange - BlueWater score of 50: (50/100)*15 = 7.5
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 50 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 7.5 = 57.5
        Assert.Equal(57.5m, score);
    }

    [Fact]
    public void CalculateDealScore_BlueWaterRatingZero_NoBonus()
    {
        // Arrange - Zero score does not trigger bonus (condition is > 0)
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 0 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Just base score
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NullBlueWaterRating_NoBonus()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = null;

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NegativeBlueWaterRating_ClampedToZero_NoBonus()
    {
        // Arrange - Negative score clamped to 0 by Max(0, value), so effectively 0 => (0/100)*15 = 0
        // But the check is OverallScore > 0, so -10 > 0 is false. No bonus applied.
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = -10 };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Negative is not > 0, so no bonus
        Assert.Equal(50m, score);
    }

    #endregion

    #region CalculateDealScore - Recent Price Reduction

    [Fact]
    public void CalculateDealScore_RecentPriceReduction_AddsBonus10()
    {
        // Arrange - ordered price history showing a genuine drop, with the
        // lower entry recorded within the trailing 30-day window. W6-11: the
        // engine detects reductions by comparing consecutive PriceHistory
        // entries (source-agnostic), not by matching a "reduced" note.
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 120000, RecordedDate = DateTime.UtcNow.AddDays(-45) },
            new() { Price = 110000, RecordedDate = DateTime.UtcNow.AddDays(-15) }
        };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 10 (recent price reduction) = 60
        Assert.Equal(60m, score);
    }

    [Fact]
    public void CalculateDealScore_OldPriceReduction_NoBonus()
    {
        // Arrange - Price reduction more than 30 days ago
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.PriceHistories = new List<PriceHistory>
        {
            new()
            {
                Price = 110000,
                RecordedDate = DateTime.Now.AddDays(-60),
                Notes = "Price reduced"
            }
        };

        var score = _sut.CalculateDealScore(boat);

        // Assert - No bonus for old price reduction
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_RecentHistoryWithoutReducedNote_NoBonus()
    {
        // Arrange - Recent date but notes do not contain "reduced"
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.PriceHistories = new List<PriceHistory>
        {
            new()
            {
                Price = 110000,
                RecordedDate = DateTime.Now.AddDays(-5),
                Notes = "Price update"
            }
        };

        var score = _sut.CalculateDealScore(boat);

        // Assert - No bonus without "reduced" keyword
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NullPriceHistories_NoBonus()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.PriceHistories = null!;

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_EmptyPriceHistories_NoBonus()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.PriceHistories = new List<PriceHistory>();

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    #endregion

    #region CalculateDealScore - Equipment Keywords

    [Fact]
    public void CalculateDealScore_EquipmentKeywords_AddsBonusPerKeyword()
    {
        // Arrange - Equipment with 3 matching keywords: radar, autopilot, gps => 3 * 2 = +6
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = new List<string> { "Has radar", "autopilot", "and gps installed" };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 6 (3 keywords * 2) = 56
        Assert.Equal(56m, score);
    }

    [Fact]
    public void CalculateDealScore_AllSixEquipmentKeywords_Adds12()
    {
        // Arrange - All 6 keywords: radar, autopilot, gps, solar, wind, generator => 6 * 2 = +12
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = new List<string> { "radar", "autopilot", "gps", "solar", "wind", "generator" };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 12 = 62
        Assert.Equal(62m, score);
    }

    [Fact]
    public void CalculateDealScore_SingleEquipmentKeyword_Adds2()
    {
        // Arrange - Only "radar" matches => 1 * 2 = +2
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = new List<string> { "radar only" };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 2 = 52
        Assert.Equal(52m, score);
    }

    [Fact]
    public void CalculateDealScore_NoMatchingEquipmentKeywords_NoBonus()
    {
        // Arrange - Equipment list but no matching keywords
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = new List<string> { "Basic sails and anchor only" };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Just base score
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_NullEquipment_NoBonus()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = null;

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_EmptyEquipment_NoBonus()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat.Equipment = new List<string>();

        var score = _sut.CalculateDealScore(boat);

        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateDealScore_EquipmentKeywordsCaseInsensitive()
    {
        // Arrange - Keywords in uppercase should still match
        var boat1 = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat1.Equipment = new List<string> { "RADAR", "AUTOPILOT", "GPS" };

        var boat2 = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: null);
        boat2.Equipment = new List<string> { "radar", "autopilot", "gps" };

        var score1 = _sut.CalculateDealScore(boat1);
        var score2 = _sut.CalculateDealScore(boat2);

        // Assert - Both should get same score
        Assert.Equal(score1, score2);
        Assert.Equal(56m, score1); // Base 50 + 3 * 2 = 56
    }

    #endregion

    #region CalculateDealScore - Score Clamping

    [Fact]
    public void CalculateDealScore_AllPositiveFactors_ClampsTo100()
    {
        // Arrange - Combine all positive factors to exceed 100:
        // Base 50 + 20 (low price/ft) + 15 (young) + 15 (BlueWater 100) + 10 (reduction) + 12 (6 keywords) = 122
        // Should be clamped to 100
        var boat = CreateTestBoatListing(price: 40000, year: DateTime.Now.Year - 3, lengthOverall: 40);
        boat.Equipment = new List<string> { "radar", "autopilot", "gps", "solar", "wind", "generator" };
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 100 };
        boat.PriceHistories = new List<PriceHistory>
        {
            new()
            {
                Price = 50000,
                RecordedDate = DateTime.Now.AddDays(-10),
                Notes = "Price reduced"
            }
        };

        var score = _sut.CalculateDealScore(boat);

        // Assert - Should be clamped to exactly 100
        Assert.Equal(100m, score);
    }

    [Fact]
    public void CalculateDealScore_AllNegativeFactors_ClampsTo0()
    {
        // Arrange - Combine negative factors to push below 0:
        // Base 50 - 10 (high price/ft) - 10 (old) = 30 (does not reach 0 with just two negatives)
        // To truly test clamping to 0, we need a scenario that can go below.
        // With current algorithm: min possible is 50 - 10 - 10 = 30 (price/ft + old boat).
        // The clamping to 0 is a safety net. Verify score >= 0.
        var boat = CreateTestBoatListing(price: 1000000, year: DateTime.Now.Year - 50, lengthOverall: 30);
        // Price per foot = $33,333 (> 15000 => -10), age = 50 (> 30 => -10)
        // Base 50 - 10 - 10 = 30

        var score = _sut.CalculateDealScore(boat);

        // Assert - Score should be >= 0 (clamped); in this case exactly 30
        Assert.True(score >= 0, $"Score should be at least 0, got {score}");
        Assert.Equal(30m, score);
    }

    [Fact]
    public void CalculateDealScore_ScoreAlwaysWithin0To100Range()
    {
        // Arrange - Test with various extreme inputs
        var boats = new[]
        {
            CreateTestBoatListing(price: 0, year: DateTime.Now.Year - 100, lengthOverall: 0),
            CreateTestBoatListing(price: decimal.MaxValue / 2, year: 1900, lengthOverall: 1),
            CreateTestBoatListing(price: 1, year: DateTime.Now.Year, lengthOverall: 100),
        };

        foreach (var boat in boats)
        {
            var score = _sut.CalculateDealScore(boat);

            Assert.True(score >= 0m && score <= 100m,
                $"Score should be between 0 and 100, got {score}");
        }
    }

    #endregion

    #region CalculateDealScore - Combined Scoring

    [Fact]
    public void CalculateDealScore_LowPricePerFoot_AndYoungBoat_CombinesBonuses()
    {
        // Arrange - Low price/ft (+20) and young boat (+15)
        var boat = CreateTestBoatListing(price: 40000, year: DateTime.Now.Year - 5, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 + 20 + 15 = 85
        Assert.Equal(85m, score);
    }

    [Fact]
    public void CalculateDealScore_HighPricePerFoot_AndOldBoat_CombinesPenalties()
    {
        // Arrange - High price/ft (-10) and old boat (-10)
        var boat = CreateTestBoatListing(price: 640000, year: DateTime.Now.Year - 35, lengthOverall: 40);

        var score = _sut.CalculateDealScore(boat);

        // Assert - Base 50 - 10 - 10 = 30
        Assert.Equal(30m, score);
    }

    #endregion

    #region GenerateDealAnalysisAsync - Valid Boat

    [Fact]
    public async Task GenerateDealAnalysisAsync_ValidBoat_ReturnsDealAnalysisResult()
    {
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("This is a great deal with competitive pricing.");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.NotNull(result);
        Assert.Equal(boat.Id, result.BoatId);
        Assert.True(result.DealScore >= 0 && result.DealScore <= 100, $"DealScore {result.DealScore} should be in [0, 100]");
        Assert.NotEmpty(result.Analysis);
        Assert.True(result.GeneratedAt <= DateTime.UtcNow, $"GeneratedAt {result.GeneratedAt:o} should not be in the future");
        Assert.True(result.PricePerFoot > 0, $"PricePerFoot should be positive but was {result.PricePerFoot}");
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_ValidBoat_CalculatesPricePerFoot()
    {
        // Arrange - $152,000 / 38ft = $4,000/ft
        var boat = CreateTestBoatListing(price: 152000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(4000m, result.PricePerFoot);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_ValidBoat_CalculatesPriceVsMarket()
    {
        // Arrange - Seed the BoatListings table so the engine's global market
        // $/ft fallback (used when no MarketTrend segment exists for this
        // make/model) computes to $8,000/ft. The boat under test is
        // $152,000 / 38ft = $4,000/ft, which is -50% vs that market avg.
        // ($80,000 / 10ft = $8,000/ft seed)
        _context.BoatListings.Add(new BoatListing
        {
            Id = 9001,
            Title = "Market Reference Seed",
            SourceUrl = "https://example.com/seed/1",
            Source = "Test",
            Make = "OtherMake",
            Model = "OtherModel",
            Year = 2020,
            Price = 80000m,
            LengthOverall = 10m,
            IsActive = true,
            IsDeleted = false,
        });
        await _context.SaveChangesAsync();

        var boat = CreateTestBoatListing(price: 152000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - (4000 - 8000) / 8000 * 100 = -50%
        Assert.Equal(-50m, result.PriceVsMarket);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_CallsLlmWithCorrectParameters()
    {
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        string? capturedPrompt = null;
        int capturedMaxTokens = 0;
        float capturedTemperature = 0;

        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .Callback<string, int, float, CancellationToken>((prompt, maxTokens, temp, _) =>
            {
                capturedPrompt = prompt;
                capturedMaxTokens = maxTokens;
                capturedTemperature = temp;
            })
            .ReturnsAsync("Analysis text");

        await _sut.GenerateDealAnalysisAsync(boat);

        Assert.NotNull(capturedPrompt);
        Assert.Equal(800, capturedMaxTokens);
        Assert.Equal(0.3f, capturedTemperature);
        Assert.Contains("TestMake", capturedPrompt);
        Assert.Contains("TestModel", capturedPrompt);
    }

    #endregion

    #region GenerateDealAnalysisAsync - Price History

    [Fact]
    public async Task GenerateDealAnalysisAsync_WithPriceHistory_CalculatesPriceChange()
    {
        // Arrange - Price dropped from $100,000 to $90,000 => -10%
        var boat = CreateTestBoatListing(price: 90000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 100000, RecordedDate = DateTime.Now.AddDays(-60) },
            new() { Price = 90000, RecordedDate = DateTime.Now.AddDays(-10), Notes = "Price reduced" }
        };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - (90000 - 100000) / 100000 * 100 = -10%
        Assert.Equal(-10m, result.PriceChangePercent);
        Assert.True(result.HasRecentPriceReduction);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_ZeroFirstPrice_PriceChangeIsZero()
    {
        // Arrange - First price is 0, which triggers division-by-zero guard
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 0, RecordedDate = DateTime.Now.AddDays(-30) },
            new() { Price = 100000, RecordedDate = DateTime.Now }
        };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - Guard returns 0 when first price is 0
        Assert.Equal(0m, result.PriceChangePercent);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_SinglePriceHistoryEntry_NoPriceChangeCalculation()
    {
        // Arrange - Only one entry means Count <= 1, no price change calc
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 100000, RecordedDate = DateTime.Now }
        };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0m, result.PriceChangePercent);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_PriceIncrease_PositivePriceChange()
    {
        // Arrange - Price went up from $80,000 to $100,000 => +25%
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 80000, RecordedDate = DateTime.Now.AddDays(-60) },
            new() { Price = 100000, RecordedDate = DateTime.Now.AddDays(-5) }
        };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - (100000 - 80000) / 80000 * 100 = 25%
        Assert.Equal(25m, result.PriceChangePercent);
    }

    #endregion

    #region GenerateDealAnalysisAsync - LLM Failure Handling

    [Fact]
    public async Task GenerateDealAnalysisAsync_LlmTimeout_UsesFallbackAnalysis()
    {
        // Arrange - OperationCanceledException simulates timeout
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - Should still return a valid result with fallback analysis
        Assert.NotNull(result);
        Assert.NotEmpty(result.Analysis);
        Assert.Contains("Deal Analysis", result.Analysis);
        MockHelpers.VerifyLogWarningCalled(_mockLogger, "timed out");
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LlmException_UsesFallbackAnalysis()
    {
        // Arrange - Generic exception simulates LLM service failure
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM service unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - Should still return a valid result with fallback analysis
        Assert.NotNull(result);
        Assert.NotEmpty(result.Analysis);
        Assert.Contains("Deal Analysis", result.Analysis);
        MockHelpers.VerifyLogWarningCalled(_mockLogger, "Failed to generate AI analysis");
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LlmTaskCanceledException_UsesFallbackAnalysis()
    {
        // Arrange - TaskCanceledException is a subclass of OperationCanceledException
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("The request was canceled due to timeout"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.NotNull(result);
        Assert.NotEmpty(result.Analysis);
    }

    #endregion

    #region GenerateDealAnalysisAsync - Fallback Analysis Content

    [Fact]
    public async Task GenerateDealAnalysisAsync_HighDealScore_FallbackShowsStrongDeal()
    {
        // Arrange - Create boat with high deal score (>= 75)
        var boat = CreateTestBoatListing(price: 40000, year: DateTime.Now.Year - 3, lengthOverall: 40);
        boat.Equipment = new List<string> { "radar", "autopilot", "gps", "solar", "wind" };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("Strong Deal", result.Analysis);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_ModerateDealScore_FallbackShowsFairDeal()
    {
        // Arrange - Create boat with moderate deal score (60 <= score < 75)
        // age < 5 → +20 → 70 (Fair Deal range, no segment/pricePerFoot contribution)
        var boat = CreateTestBoatListing(price: 280000, year: DateTime.Now.Year - 2, lengthOverall: 40);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("Fair Deal", result.Analysis);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LowDealScore_FallbackShowsProceedCarefully()
    {
        // Arrange - Create boat with low deal score (< 60)
        var boat = CreateTestBoatListing(price: 800000, year: DateTime.Now.Year - 40, lengthOverall: 40);
        // Price/ft = 20000 => -10, age 40 => -10 => total = 30 (Proceed Carefully range)
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("Proceed Carefully", result.Analysis);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_HighScore_FallbackRecommendsSurvey()
    {
        // Arrange - age<5 (+20) + high BWR (+15) => 85, triggers "solid opportunity"
        var boat = CreateTestBoatListing(price: 40000, year: DateTime.Now.Year - 2, lengthOverall: 40);
        boat.BlueWaterRating = new BlueWaterRating { OverallScore = 9m };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("solid opportunity", result.Analysis);
        Assert.Contains("survey", result.Analysis, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LowScore_FallbackRecommendsReview()
    {
        // Arrange - Score < 70 triggers "Review comparable boats" recommendation
        var boat = CreateTestBoatListing(price: 400000, year: DateTime.Now.Year - 25, lengthOverall: 40);
        // Price/ft = 10000 (no modifier), age 25 (no modifier) => total = 50
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("Review comparable boats", result.Analysis);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_WithRecentReduction_FallbackMentionsMotivatedSeller()
    {
        var boat = CreateTestBoatListing(price: 100000, year: DateTime.Now.Year - 25, lengthOverall: 40);
        boat.PriceHistories = new List<PriceHistory>
        {
            new() { Price = 110000, RecordedDate = DateTime.Now.AddDays(-60) },
            new() { Price = 100000, RecordedDate = DateTime.Now.AddDays(-5), Notes = "Price reduced" }
        };
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM unavailable"));

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Contains("motivated seller", result.Analysis);
    }

    #endregion

    #region GenerateDealAnalysisAsync - Edge Cases

    [Fact]
    public async Task GenerateDealAnalysisAsync_ZeroLength_NoPricePerFootCalculation()
    {
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 0);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0m, result.PricePerFoot);
        Assert.Equal(0m, result.PriceVsMarket);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_NullLength_NoPricePerFootCalculation()
    {
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: null);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0m, result.PricePerFoot);
        Assert.Equal(0m, result.PriceVsMarket);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_NullPriceHistories_NoPriceChange()
    {
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = null!;
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0m, result.PriceChangePercent);
        Assert.False(result.HasRecentPriceReduction);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_EmptyPriceHistories_NoPriceChange()
    {
        var boat = CreateTestBoatListing(price: 100000, year: 2020, lengthOverall: 38);
        boat.PriceHistories = new List<PriceHistory>();
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0m, result.PriceChangePercent);
        Assert.False(result.HasRecentPriceReduction);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LlmSuccess_LogsInformation()
    {
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Great analysis here");

        await _sut.GenerateDealAnalysisAsync(boat);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Generated AI deal analysis");
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_LlmSuccess_ReturnsLlmAnalysisNotFallback()
    {
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        var expectedAnalysis = "This is a comprehensive AI-generated analysis of the deal.";
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAnalysis);

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // Assert - Should use the LLM response, not fallback
        Assert.Equal(expectedAnalysis, result.Analysis);
    }

    #endregion

    #region GenerateDealAnalysisAsync - Structured Insights (MarketComparison + DaysOnMarket)

    [Fact]
    public async Task GenerateDealAnalysisAsync_WithSegment_PopulatesMarketComparison()
    {
        // Arrange - Seed a MarketTrend segment whose key matches this boat's
        // TestMake/TestModel (no price/length/location filters). PopulateStructuredInsights
        // copies the segment distribution into result.MarketComparison only when
        // ActiveListingCount > 0. Boat is $150,000, which sits at 60% of the
        // [100000, 200000] band.
        var segmentKey = MarketSegmentKey.Compute(new MarketQuery(
            MinPrice: null, MaxPrice: null, MinLengthFt: null, MaxLengthFt: null,
            Make: "TestMake", Model: "TestModel", Locations: new[] { "CA" }, TopCount: 0));

        _context.MarketTrends.Add(new MarketTrend
        {
            Make = "TestMake",
            Model = "TestModel",
            SegmentKey = segmentKey,
            AveragePrice = 150000m,
            MedianPrice = 145000m,
            MinPrice = 100000m,
            MaxPrice = 200000m,
            ActiveListingCount = 5,
            PeriodType = "Rolling90d",
            TrendDate = DateTime.UtcNow,
            PeriodStart = DateTime.UtcNow.AddMonths(-3),
            PeriodEnd = DateTime.UtcNow,
        });
        await _context.SaveChangesAsync();

        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        // (150000 - 100000) / (200000 - 100000) * 100 = 50, clamped & rounded.
        Assert.Equal(5m, result.MarketComparison.SampleSize);
        Assert.Equal(150000m, result.MarketComparison.AveragePrice);
        Assert.Equal(145000m, result.MarketComparison.MedianPrice);
        Assert.Equal(100000m, result.MarketComparison.MinPrice);
        Assert.Equal(200000m, result.MarketComparison.MaxPrice);
        Assert.Equal(50m, result.MarketComparison.Percentile);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_NoSegment_MarketComparisonSampleSizeZero()
    {
        // Arrange - No MarketTrend row for this make/model, so the segment
        // lookup returns null and the comparison card is left at its zero
        // default (SPA hides the card on SampleSize == 0).
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(0, result.MarketComparison.SampleSize);
    }

    [Fact]
    public async Task GenerateDealAnalysisAsync_CalculatesDaysOnMarket()
    {
        // Arrange - Listing first seen 45 days ago.
        var boat = CreateTestBoatListing(price: 150000, year: 2020, lengthOverall: 38);
        boat.FirstSeenDate = DateTime.UtcNow.AddDays(-45);
        _mockLlmEngine
            .Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Analysis text");

        var result = await _sut.GenerateDealAnalysisAsync(boat);

        Assert.Equal(45, result.DaysOnMarket);
    }

    #endregion

    #region Helper Methods

    private BoatListing CreateTestBoatListing(decimal price, int year, decimal? lengthOverall)
    {
        return new BoatListing
        {
            Id = 1,
            Title = $"{year} Test Boat 40",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Make = "TestMake",
            Model = "TestModel",
            Year = year,
            Price = price,
            LengthOverall = lengthOverall,
            City = "San Diego",
            State = "CA"
        };
    }

    private BoatListing CreateTestBoatListingWithNullYear(decimal price, decimal? lengthOverall)
    {
        return new BoatListing
        {
            Id = 1,
            Title = "Unknown Year Test Boat",
            SourceUrl = "https://example.com/boat/1",
            Source = "Test",
            Make = "TestMake",
            Model = "TestModel",
            Year = null,
            Price = price,
            LengthOverall = lengthOverall,
            City = "San Diego",
            State = "CA"
        };
    }

    #endregion
}
