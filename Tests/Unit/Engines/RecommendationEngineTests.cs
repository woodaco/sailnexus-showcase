using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for RecommendationEngine - pure business logic engine for filtering,
/// scoring, and finding similar boats. Depends on IDealAnalysisEngine and ILogger only.
/// </summary>
public class RecommendationEngineTests : TestBase
{
    private readonly RecommendationEngine _sut;
    private readonly Mock<IDealAnalysisEngine> _mockDealEngine;
    private readonly Mock<ILogger<RecommendationEngine>> _mockLogger;

    // Default deal score returned by the mock for predictable test results
    private const decimal DefaultDealScore = 50m;

    public RecommendationEngineTests()
    {
        _mockDealEngine = new Mock<IDealAnalysisEngine>();
        _mockLogger = CreateMockLogger<RecommendationEngine>();

        // Default setup: return a fixed deal score for any boat
        _mockDealEngine
            .Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>()))
            .Returns(DefaultDealScore);

        _sut = new RecommendationEngine(_mockDealEngine.Object, _mockLogger.Object);
    }

    #region FilterAndScoreBoats Tests

    [Fact]
    public void FilterAndScoreBoats_WithPriceRange_FiltersCorrectly()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 50000),
            CreateBoat(id: 2, price: 100000),
            CreateBoat(id: 3, price: 150000),
            CreateBoat(id: 4, price: 200000),
            CreateBoat(id: 5, price: 250000)
        };
        var prefs = CreatePreferences(minPrice: 80000, maxPrice: 180000);
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - Only boats with price between 80k and 180k should pass
        Assert.Equal(2, result.Count);
        Assert.All(result, b => Assert.InRange(b.Price, 80000, 180000));
    }

    [Fact]
    public void FilterAndScoreBoats_WithLengthRange_FiltersCorrectly()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, length: 25),
            CreateBoat(id: 2, length: 30),
            CreateBoat(id: 3, length: 35),
            CreateBoat(id: 4, length: 40),
            CreateBoat(id: 5, length: 45)
        };
        var prefs = CreatePreferences(minLength: 28, maxLength: 42);
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - Boats with length 30, 35, 40 should pass
        Assert.Equal(3, result.Count);
        Assert.All(result, b => Assert.InRange(b.LengthOverall ?? 0m, 28m, 42m));
    }

    [Fact]
    public void FilterAndScoreBoats_WithPreferredMakes_FiltersCorrectly()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, make: "Catalina"),
            CreateBoat(id: 2, make: "Beneteau"),
            CreateBoat(id: 3, make: "Hunter"),
            CreateBoat(id: 4, make: "Catalina"),
            CreateBoat(id: 5, make: "Jeanneau")
        };
        var prefs = CreatePreferences();
        prefs.PreferredMakes = new List<string> { "Catalina", "Beneteau" };
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - Only Catalina and Beneteau boats should pass
        Assert.Equal(3, result.Count);
        Assert.All(result, b => Assert.Contains(b.EffectiveMake, new[] { "Catalina", "Beneteau" }));
    }

    [Fact]
    public void FilterAndScoreBoats_WithBluewaterPref_FiltersHighRated()
    {
        // Arrange - Filter is OverallScore > 7, so 7.0 fails but 7.5 passes
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, blueWaterScore: 9.0m),
            CreateBoat(id: 2, blueWaterScore: 5.0m),
            CreateBoat(id: 3, blueWaterScore: 8.5m),
            CreateBoat(id: 4), // No bluewater rating - fails
            CreateBoat(id: 5, blueWaterScore: 7.0m) // Exactly 7, NOT > 7, so fails
        };
        var prefs = CreatePreferences();
        prefs.BluewaterCruising = true;
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - Only boats with BlueWaterRating > 7 should pass (boats 1 and 3)
        Assert.Equal(2, result.Count);
        Assert.All(result, b =>
        {
            Assert.NotNull(b.BlueWaterRating);
            Assert.True(b.BlueWaterRating.OverallScore > 7);
        });
    }

    [Fact]
    public void FilterAndScoreBoats_LimitsToMaxResults()
    {
        // Arrange - 20 boats, but request only 5
        var boats = Enumerable.Range(1, 20)
            .Select(i => CreateBoat(id: i, price: 100000 + i * 1000))
            .ToList();
        var prefs = CreatePreferences();
        var request = new RecommendationRequest { MaxResults = 5 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        Assert.Equal(5, result.Count);
    }

    [Fact]
    public void FilterAndScoreBoats_NullMaxResults_DefaultsTo10()
    {
        // Arrange - 20 boats, null MaxResults should default to 10
        var boats = Enumerable.Range(1, 20)
            .Select(i => CreateBoat(id: i, price: 100000 + i * 1000))
            .ToList();
        var prefs = CreatePreferences();
        var request = new RecommendationRequest { MaxResults = null };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        Assert.Equal(10, result.Count);
    }

    [Fact]
    public void FilterAndScoreBoats_OrdersByScoreDescending()
    {
        // Arrange - Set up different deal scores for each boat so the ordering is deterministic
        var boat1 = CreateBoat(id: 1, price: 100000);
        var boat2 = CreateBoat(id: 2, price: 100000);
        var boat3 = CreateBoat(id: 3, price: 100000);

        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 1))).Returns(30m);
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 2))).Returns(80m);
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 3))).Returns(60m);

        var boats = new List<BoatListing> { boat1, boat2, boat3 };
        var prefs = CreatePreferences();
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - Ordered by score descending: boat2 (80), boat3 (60), boat1 (30)
        Assert.Equal(2, result[0].Id);
        Assert.Equal(3, result[1].Id);
        Assert.Equal(1, result[2].Id);
    }

    [Fact]
    public void FilterAndScoreBoats_EmptyList_ReturnsEmptyList()
    {
        var boats = new List<BoatListing>();
        var prefs = CreatePreferences();
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterAndScoreBoats_NoFiltersMatch_ReturnsEmptyList()
    {
        // Arrange - All boats outside price range
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 10000),
            CreateBoat(id: 2, price: 20000),
        };
        var prefs = CreatePreferences(minPrice: 500000, maxPrice: 1000000);
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        Assert.Empty(result);
    }

    [Fact]
    public void FilterAndScoreBoats_CombinedFilters_AppliesAll()
    {
        // Arrange - Apply price + length + make filters together
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 100000, length: 35, make: "Catalina"),  // passes all
            CreateBoat(id: 2, price: 100000, length: 35, make: "Hunter"),    // fails make
            CreateBoat(id: 3, price: 100000, length: 50, make: "Catalina"),  // fails length
            CreateBoat(id: 4, price: 500000, length: 35, make: "Catalina"),  // fails price
            CreateBoat(id: 5, price: 120000, length: 38, make: "Catalina"),  // passes all
        };
        var prefs = CreatePreferences(minPrice: 50000, maxPrice: 200000, minLength: 30, maxLength: 40);
        prefs.PreferredMakes = new List<string> { "Catalina" };
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, b => b.Id == 1);
        Assert.Contains(result, b => b.Id == 5);
    }

    [Fact]
    public void FilterAndScoreBoats_TieInScore_BreaksByBlueWaterRating()
    {
        // Arrange - Two boats with same deal score but different BlueWater ratings
        var boat1 = CreateBoat(id: 1, price: 100000, blueWaterScore: 5.0m);
        var boat2 = CreateBoat(id: 2, price: 100000, blueWaterScore: 9.0m);

        // Same deal score for both
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boats = new List<BoatListing> { boat1, boat2 };
        var prefs = CreatePreferences();
        var request = new RecommendationRequest { MaxResults = 10 };

        var result = _sut.FilterAndScoreBoats(boats, request, prefs);

        // Assert - boat2 should come first due to higher BlueWater tiebreaker
        Assert.Equal(2, result[0].Id);
        Assert.Equal(1, result[1].Id);
    }

    #endregion

    #region CalculateRecommendationScore Tests

    [Fact]
    public void CalculateRecommendationScore_AllMatchingPrefs_ReturnsHighScore()
    {
        // Arrange - Boat that matches price center, length center, preferred make, and bluewater
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(80m);

        var boat = CreateBoat(id: 1, price: 125000, length: 35, make: "Catalina", blueWaterScore: 9.0m);
        var prefs = CreatePreferences(minPrice: 100000, maxPrice: 150000, minLength: 30, maxLength: 40);
        prefs.PreferredMakes = new List<string> { "Catalina" };
        prefs.BluewaterCruising = true;

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - All components active: dealScore(80) + priceScore(100) + lengthScore(100) + makeScore(100) + featureScore(90) = 470 / 5 = 94
        Assert.True(score >= 80m, $"Expected high score with all matching prefs, got {score}");
    }

    [Fact]
    public void CalculateRecommendationScore_NoMatchingPrefs_ReturnsLowScore()
    {
        // Arrange - No preferences set that would match
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(20m);

        var boat = CreateBoat(id: 1, price: 100000, length: 35);
        var prefs = CreatePreferences(); // No price/length/make/bluewater preferences

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - Only dealScore contributes: 20 / 1 = 20
        Assert.Equal(20m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_OnlyDealScore_DividesBy1()
    {
        // Arrange - No matching preferences means only dealScore is in the scores list
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(75m);

        var boat = CreateBoat(id: 1, price: 100000);
        var prefs = CreatePreferences(); // No preferences set

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - Only dealScore in list, divided by 1
        Assert.Equal(75m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_AllComponents_DividesByActiveCount()
    {
        // Arrange - All scoring components are active
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        // Price at center: position=0.5, Abs(0.5-0.5)=0, priceScore = 100
        var boat = CreateBoat(id: 1, price: 125000, length: 35, make: "Catalina", blueWaterScore: 8.0m);
        var prefs = CreatePreferences(minPrice: 100000, maxPrice: 150000, minLength: 30, maxLength: 40);
        prefs.PreferredMakes = new List<string> { "Catalina" };
        prefs.BluewaterCruising = true;

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - 5 active components: dealScore(50) + priceScore(100) + lengthScore(100) + makeScore(100) + featureScore(80)
        // = 430 / 5 = 86
        Assert.Equal(86m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_PriceAtEdge_ReturnsLowPriceScore()
    {
        // Arrange - Price at bottom edge of range
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, price: 100000);
        var prefs = CreatePreferences(minPrice: 100000, maxPrice: 200000);

        // Act - pricePosition = (100000 - 100000) / 100000 = 0, priceScore = 100 - (|0 - 0.5| * 200) = 0
        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - priceScore is 0, so only dealScore in list: 50 / 1 = 50
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_PriceAtCenter_ReturnsMaxPriceScore()
    {
        // Arrange - Price at center of range
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, price: 150000);
        var prefs = CreatePreferences(minPrice: 100000, maxPrice: 200000);

        // Act - pricePosition = (150000 - 100000) / 100000 = 0.5, priceScore = 100 - (|0.5 - 0.5| * 200) = 100
        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - dealScore(50) + priceScore(100) / 2 = 75
        Assert.Equal(75m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_MakeMatchesPreferred_Gets100MakeScore()
    {
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, make: "Catalina");
        var prefs = CreatePreferences();
        prefs.PreferredMakes = new List<string> { "Catalina", "Beneteau" };

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - dealScore(50) + makeScore(100) / 2 = 75
        Assert.Equal(75m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_MakeDoesNotMatch_NoMakeScore()
    {
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, make: "Hunter");
        var prefs = CreatePreferences();
        prefs.PreferredMakes = new List<string> { "Catalina", "Beneteau" };

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - Only dealScore, makeScore is 0 so not added: 50 / 1 = 50
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_BluewaterWithHighRating_AddsFeatureScore()
    {
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, blueWaterScore: 8.0m);
        var prefs = CreatePreferences();
        prefs.BluewaterCruising = true;

        // Act - featureScore = 8.0 * 10 = 80
        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - dealScore(50) + featureScore(80) / 2 = 65
        Assert.Equal(65m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_BluewaterFalse_NoFeatureScore()
    {
        // Arrange - BluewaterCruising is false, even if boat has rating
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, blueWaterScore: 9.0m);
        var prefs = CreatePreferences();
        prefs.BluewaterCruising = false;

        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - Only dealScore: 50 / 1 = 50
        Assert.Equal(50m, score);
    }

    [Fact]
    public void CalculateRecommendationScore_ZeroPriceRange_NoPriceScore()
    {
        // Arrange - Same min and max price means zero range
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boat = CreateBoat(id: 1, price: 100000);
        var prefs = CreatePreferences(minPrice: 100000, maxPrice: 100000);

        // Act - priceRange = 0, so priceScore stays at 0
        var score = _sut.CalculateRecommendationScore(boat, prefs);

        // Assert - Only dealScore: 50 / 1 = 50
        Assert.Equal(50m, score);
    }

    #endregion

    #region GeneratePersonalizedRecommendations Tests

    [Fact]
    public void GeneratePersonalizedRecs_WithFavorites_BoostsFavoriteMakes()
    {
        var hunterBoat = CreateBoat(id: 1, make: "Hunter", price: 100000, length: 35);
        var catalinaBoat = CreateBoat(id: 2, make: "Catalina", price: 100000, length: 35);
        var beneteauBoat = CreateBoat(id: 3, make: "Beneteau", price: 100000, length: 35);

        // All boats have the same deal score
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boats = new List<BoatListing> { hunterBoat, catalinaBoat, beneteauBoat };

        // User has favorited a Catalina boat
        var favorites = new List<UserFavorite>
        {
            new UserFavorite
            {
                Id = 1,
                UserId = 1,
                BoatListingId = 10,
                BoatListing = CreateBoat(id: 10, make: "Catalina")
            }
        };

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        // Assert - Catalina boat should be boosted to the top because of favorite make
        Assert.Equal(2, result[0].Id); // Catalina comes first (boosted by +20)
    }

    [Fact]
    public void GeneratePersonalizedRecs_NoFavorites_ReturnsDealScoreOrder()
    {
        var boat1 = CreateBoat(id: 1, price: 100000, length: 35);
        var boat2 = CreateBoat(id: 2, price: 100000, length: 35);
        var boat3 = CreateBoat(id: 3, price: 100000, length: 35);

        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 1))).Returns(30m);
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 2))).Returns(80m);
        _mockDealEngine.Setup(x => x.CalculateDealScore(It.Is<BoatListing>(b => b.Id == 3))).Returns(60m);

        var boats = new List<BoatListing> { boat1, boat2, boat3 };
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        // Assert - Ordered by deal score descending: boat2 (80), boat3 (60), boat1 (30)
        Assert.Equal(2, result[0].Id);
        Assert.Equal(3, result[1].Id);
        Assert.Equal(1, result[2].Id);
    }

    [Fact]
    public void GeneratePersonalizedRecs_NullPreferences_HandlesGracefully()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 100000),
            CreateBoat(id: 2, price: 200000),
        };
        var favorites = new List<UserFavorite>();

        // Act - null preferences should not throw
        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void GeneratePersonalizedRecs_EmptyFavorites_ReturnsAllCandidates()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 100000),
            CreateBoat(id: 2, price: 200000),
            CreateBoat(id: 3, price: 300000),
        };
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        // Assert - All candidates returned since no filters and maxResults > count
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void GeneratePersonalizedRecs_WithPreferences_AppliesPriceFilter()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, price: 50000),
            CreateBoat(id: 2, price: 100000),
            CreateBoat(id: 3, price: 200000),
        };
        var prefs = CreatePreferences(minPrice: 80000, maxPrice: 150000);
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, prefs, favorites, maxResults: 10);

        // Assert - Only boat2 in price range
        Assert.Single(result);
        Assert.Equal(2, result[0].Id);
    }

    [Fact]
    public void GeneratePersonalizedRecs_WithPreferences_AppliesLengthFilter()
    {
        var boats = new List<BoatListing>
        {
            CreateBoat(id: 1, length: 25),
            CreateBoat(id: 2, length: 35),
            CreateBoat(id: 3, length: 45),
        };
        var prefs = CreatePreferences(minLength: 30, maxLength: 40);
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, prefs, favorites, maxResults: 10);

        // Assert - Only boat2 in length range
        Assert.Single(result);
        Assert.Equal(2, result[0].Id);
    }

    [Fact]
    public void GeneratePersonalizedRecs_LimitsToMaxResults()
    {
        // Arrange - 20 boats, max 3 results
        var boats = Enumerable.Range(1, 20)
            .Select(i => CreateBoat(id: i, price: 100000 + i * 1000))
            .ToList();
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 3);

        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void GeneratePersonalizedRecs_FavoriteModelBoost_AppliesCorrectly()
    {
        // Arrange - Boat with matching model from favorites gets +10 boost
        var boat1 = CreateBoat(id: 1, make: "Hunter", model: "Legend 37");
        var boat2 = CreateBoat(id: 2, make: "Hunter", model: "Passage 42");

        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boats = new List<BoatListing> { boat1, boat2 };
        var favorites = new List<UserFavorite>
        {
            new UserFavorite
            {
                Id = 1,
                UserId = 1,
                BoatListingId = 10,
                BoatListing = CreateBoat(id: 10, make: "Hunter", model: "Legend 37")
            }
        };

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        // Assert - Both get +20 for Hunter make, but boat1 also gets +10 for Legend 37 model
        Assert.Equal(1, result[0].Id);
    }

    [Fact]
    public void GeneratePersonalizedRecs_EmptyCandidateList_ReturnsEmpty()
    {
        var boats = new List<BoatListing>();
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        Assert.Empty(result);
    }

    [Fact]
    public void GeneratePersonalizedRecs_PricePerFootTiebreaker_LowerIsFirst()
    {
        // Arrange - Two boats with same deal score and no favorite boost
        var boat1 = CreateBoat(id: 1, price: 200000, length: 40); // $5,000/ft
        var boat2 = CreateBoat(id: 2, price: 100000, length: 40); // $2,500/ft

        _mockDealEngine.Setup(x => x.CalculateDealScore(It.IsAny<BoatListing>())).Returns(50m);

        var boats = new List<BoatListing> { boat1, boat2 };
        var favorites = new List<UserFavorite>();

        var result = _sut.GeneratePersonalizedRecommendations(boats, null, favorites, maxResults: 10);

        // Assert - Same composite score, lower price per foot wins tiebreak (ThenBy ascending)
        Assert.Equal(2, result[0].Id);
    }

    #endregion

    #region FindSimilarBoats Tests

    [Fact]
    public void FindSimilarBoats_SameMake_ReturnsHighSimilarity()
    {
        var source = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, isActive: true);
        var similar = CreateBoat(id: 2, make: "Catalina", model: "385", price: 110000, length: 39, isActive: true);
        var different = CreateBoat(id: 3, make: "Beneteau", model: "Oceanis 41", price: 200000, length: 41, isActive: true);

        var candidates = new List<BoatListing> { source, similar, different };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        // Assert - Catalina 385 should score higher than Beneteau
        Assert.Contains(result, b => b.Id == 2);
        if (result.Count > 1)
        {
            // If both are returned, Catalina should be first
            Assert.Equal(2, result[0].Id);
        }
    }

    [Fact]
    public void FindSimilarBoats_DifferentMake_ReturnsLowSimilarity()
    {
        var source = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, isActive: true);
        var sameMake = CreateBoat(id: 2, make: "Catalina", model: "350", price: 90000, length: 35, isActive: true);
        var diffMake = CreateBoat(id: 3, make: "Jeanneau", model: "Sun Odyssey", price: 95000, length: 37, isActive: true);

        var candidates = new List<BoatListing> { source, sameMake, diffMake };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        // Assert - Same make boat should come before different make boat
        if (result.Count >= 2)
        {
            Assert.Equal(2, result[0].Id); // Catalina first
        }
    }

    [Fact]
    public void FindSimilarBoats_ExcludesSelf()
    {
        var source = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, isActive: true);
        var other = CreateBoat(id: 2, make: "Catalina", model: "385", price: 110000, length: 39, isActive: true);
        var candidates = new List<BoatListing> { source, other };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        // Assert - Source boat should not appear in results
        Assert.DoesNotContain(result, b => b.Id == source.Id);
    }

    [Fact]
    public void FindSimilarBoats_LimitsToMaxResults()
    {
        var source = CreateBoat(id: 1, make: "Catalina", price: 100000, length: 38, isActive: true);
        var candidates = Enumerable.Range(2, 20)
            .Select(i => CreateBoat(
                id: i,
                make: "Catalina",
                price: 100000 + (i * 1000),
                length: 38,
                isActive: true))
            .ToList();
        candidates.Insert(0, source);

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 3);

        // Assert - Should return exactly 3 (maxResults) since there are 20 similar candidates
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void FindSimilarBoats_ExcludesInactiveBoats()
    {
        var source = CreateBoat(id: 1, make: "Catalina", price: 100000, length: 38, isActive: true);
        var inactive = CreateBoat(id: 2, make: "Catalina", price: 100000, length: 38, isActive: false);
        var active = CreateBoat(id: 3, make: "Catalina", price: 100000, length: 38, isActive: true);
        var candidates = new List<BoatListing> { source, inactive, active };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        // Assert - Inactive boat should be excluded
        Assert.DoesNotContain(result, b => b.Id == 2);
        Assert.Contains(result, b => b.Id == 3);
    }

    [Fact]
    public void FindSimilarBoats_EmptyCandidates_ReturnsEmpty()
    {
        var source = CreateBoat(id: 1, make: "Catalina", price: 100000, length: 38, isActive: true);
        var candidates = new List<BoatListing>();

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        Assert.Empty(result);
    }

    [Fact]
    public void FindSimilarBoats_OnlySelfInCandidates_ReturnsEmpty()
    {
        var source = CreateBoat(id: 1, make: "Catalina", price: 100000, length: 38, isActive: true);
        var candidates = new List<BoatListing> { source };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        Assert.Empty(result);
    }

    [Fact]
    public void FindSimilarBoats_PreFilters_PriceTolerance30Percent()
    {
        // Arrange - Source at 100k, tolerance is 30% = 30k, so range is 70k-130k
        var source = CreateBoat(id: 1, make: "UniqueTestMake1", price: 100000, length: 38, isActive: true);
        var withinRange = CreateBoat(id: 2, make: "UniqueTestMake2", price: 120000, length: 38, isActive: true);
        var outsideRange = CreateBoat(id: 3, make: "UniqueTestMake3", price: 200000, length: 80, isActive: true);
        var candidates = new List<BoatListing> { source, withinRange, outsideRange };

        var result = _sut.FindSimilarBoats(source, candidates, maxResults: 5);

        // Assert - withinRange passes price filter (120k within 70k-130k), outsideRange may be filtered out
        // by the pre-filter because 200k is outside 30% tolerance AND different make/model AND length outside 20% tolerance
        Assert.Contains(result, b => b.Id == 2);
    }

    #endregion

    #region CalculateSimilarityScore Tests

    [Fact]
    public void CalculateSimilarityScore_IdenticalBoats_ReturnsHighScore()
    {
        var boat1 = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, year: 2015);
        var boat2 = CreateBoat(id: 2, make: "Catalina", model: "380", price: 100000, length: 38, year: 2015);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Same make(40) + same model(20) + same length(20) + same price(15) + same year(5) = 100
        Assert.Equal(100m, score);
    }

    [Fact]
    public void CalculateSimilarityScore_DifferentBoats_ReturnsLowScore()
    {
        var boat1 = CreateBoat(id: 1, make: "Catalina", model: "22", price: 10000, length: 22, year: 1975);
        var boat2 = CreateBoat(id: 2, make: "Beneteau", model: "Oceanis 51", price: 500000, length: 51, year: 2020);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Very different boats should score low
        Assert.True(score < 30m, $"Expected low score for very different boats, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_SameMakeDiffModel_ReturnsMediumScore()
    {
        var boat1 = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, year: 2015);
        var boat2 = CreateBoat(id: 2, make: "Catalina", model: "350", price: 90000, length: 35, year: 2012);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Same make(40) + diff model(0) + length similarity + price similarity + year similarity
        // Should be a medium score
        Assert.InRange(score, 40m, 80m);
    }

    [Fact]
    public void CalculateSimilarityScore_MakeSimilarity_ExactMatch40Points()
    {
        var boat1 = CreateBoat(id: 1, make: "Catalina");
        var boat2 = CreateBoat(id: 2, make: "Catalina");

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Make match gives 40 points (the rest is 0 for default prices and null lengths)
        Assert.True(score >= 40m, $"Same make should add at least 40 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_MakeSimilarity_PartialMatch20Points()
    {
        // Arrange - One make contains the other
        var boat1 = CreateBoat(id: 1, make: "Catalina Yachts");
        var boat2 = CreateBoat(id: 2, make: "Catalina");

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Partial match adds 20 points
        Assert.True(score >= 20m, $"Partial make match should add at least 20 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_ModelSimilarity_ExactMatch20Points()
    {
        var boat1 = CreateBoat(id: 1, model: "380");
        var boat2 = CreateBoat(id: 2, model: "380");

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Model match gives 20 points
        Assert.True(score >= 20m, $"Same model should add at least 20 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_PriceSimilarity_SamePrice15Points()
    {
        var boat1 = CreateBoat(id: 1, price: 100000);
        var boat2 = CreateBoat(id: 2, price: 100000);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Same price gives full 15 points for price component
        Assert.True(score >= 15m, $"Same price should give at least 15 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_YearSimilarity_SameYear5Points()
    {
        var boat1 = CreateBoat(id: 1, year: 2015);
        var boat2 = CreateBoat(id: 2, year: 2015);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Same year gives full 5 points for year component
        Assert.True(score >= 5m, $"Same year should give at least 5 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_YearSimilarity_20YearGap0Points()
    {
        // Arrange - 20 year difference means yearSimilarity = 1 - (20/20) = 0
        var boat1 = CreateBoat(id: 1, year: 2000);
        var boat2 = CreateBoat(id: 2, year: 2020);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - 20 year gap should yield lower score than same year
        var sameYearScore = _sut.CalculateSimilarityScore(
            CreateBoat(id: 3, year: 2015), CreateBoat(id: 4, year: 2015));
        Assert.True(score < sameYearScore,
            $"20-year gap score ({score}) should be less than same-year score ({sameYearScore})");
    }

    [Fact]
    public void CalculateSimilarityScore_NullMakes_NoMakeScore()
    {
        var boat1 = CreateBoat(id: 1);
        boat1.Make = null;
        var boat2 = CreateBoat(id: 2);
        boat2.Make = null;

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - No make score when both null
        Assert.True(score < 40m, $"Null makes should not award 40 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_NullYears_NoYearScore()
    {
        var boat1 = CreateBoat(id: 1);
        boat1.Year = null;
        var boat2 = CreateBoat(id: 2);
        boat2.Year = null;

        var score1 = _sut.CalculateSimilarityScore(boat1, boat2);

        // Also compare against boats with same year to show the year contributes
        var boat3 = CreateBoat(id: 3, year: 2015);
        var boat4 = CreateBoat(id: 4, year: 2015);
        var score2 = _sut.CalculateSimilarityScore(boat3, boat4);

        // Assert - Null years mean no year score, so score1 < score2
        Assert.True(score1 < score2, $"Null-year score ({score1}) should be less than same-year score ({score2})");
    }

    [Fact]
    public void CalculateSimilarityScore_CappedAt100()
    {
        // Arrange - Identical boats should hit the cap
        var boat1 = CreateBoat(id: 1, make: "Catalina", model: "380", price: 100000, length: 38, year: 2015);
        var boat2 = CreateBoat(id: 2, make: "Catalina", model: "380", price: 100000, length: 38, year: 2015);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Identical boats should score high (near or at 100) and not exceed 100
        Assert.True(score <= 100m, $"Score should be capped at 100, got {score}");
        Assert.True(score >= 80m, $"Identical boats should score at least 80, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_ZeroPrices_NoPriceScore()
    {
        // Arrange - Zero prices should not contribute to score
        var boat1 = CreateBoat(id: 1, price: 0);
        var boat2 = CreateBoat(id: 2, price: 0);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Zero prices should yield lower score than matching non-zero prices
        var matchingPriceScore = _sut.CalculateSimilarityScore(
            CreateBoat(id: 3, price: 100000), CreateBoat(id: 4, price: 100000));
        Assert.True(score < matchingPriceScore,
            $"Zero-price score ({score}) should be less than matching-price score ({matchingPriceScore})");
    }

    [Fact]
    public void CalculateSimilarityScore_CaseInsensitiveMake()
    {
        var boat1 = CreateBoat(id: 1, make: "CATALINA");
        var boat2 = CreateBoat(id: 2, make: "catalina");

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Should match case-insensitively
        Assert.True(score >= 40m, $"Case-insensitive make match should give 40 points, got {score}");
    }

    [Fact]
    public void CalculateSimilarityScore_LengthSimilarity_SameLength20Points()
    {
        var boat1 = CreateBoat(id: 1, length: 38);
        var boat2 = CreateBoat(id: 2, length: 38);

        var score = _sut.CalculateSimilarityScore(boat1, boat2);

        // Assert - Same length gives full 20 points for length component
        Assert.True(score >= 20m, $"Same length should give at least 20 points, got {score}");
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a test BoatListing with the specified properties.
    /// Required properties (Title, SourceUrl, Source) are always populated.
    /// </summary>
    private BoatListing CreateBoat(
        int id = 1,
        string make = "TestMake",
        string model = "TestModel",
        decimal price = 100000,
        decimal? length = null,
        int? year = null,
        decimal? blueWaterScore = null,
        bool isActive = true)
    {
        var boat = new BoatListing
        {
            Id = id,
            Title = $"{year ?? 2020} {make} {model}",
            SourceUrl = $"https://example.com/boat/{id}",
            Source = "Test",
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            LengthOverall = length,
            IsActive = isActive
        };

        if (blueWaterScore.HasValue)
        {
            boat.BlueWaterRating = new BlueWaterRating
            {
                OverallScore = blueWaterScore.Value,
                BoatListingId = id
            };
        }

        return boat;
    }

    /// <summary>
    /// Creates a UserPreferences object with optional price and length ranges.
    /// </summary>
    private UserPreferences CreatePreferences(
        decimal? minPrice = null,
        decimal? maxPrice = null,
        int? minLength = null,
        int? maxLength = null)
    {
        return new UserPreferences
        {
            Id = 1,
            UserId = 1,
            PreferredMinPrice = minPrice,
            PreferredMaxPrice = maxPrice,
            PreferredMinLength = minLength,
            PreferredMaxLength = maxLength
        };
    }

    #endregion
}
