using Microsoft.Extensions.Caching.Distributed;
using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for BoatSimilarityManager — the slice of the former
/// RecommendationManager god-class that owns boat-to-boat similarity
/// (FindSimilarBoatsAsync) and the trending feed (GetTrendingBoatsAsync).
///
/// Migrated from the legacy RecommendationManagerTests during T-0688 Wave E.
/// </summary>
public class BoatSimilarityManagerTests : TestBase
{
    private readonly Mock<IDistributedCache> _mockDistributedCache;
    private readonly Mock<ISemanticServiceHealthClient> _mockSemanticHealth;
    private readonly Mock<ISemanticSearchClient> _mockSemanticSearch;
    private readonly Mock<IClusterMembershipRepository> _mockClusterMembership;
    private readonly RecommendationSeasonalHelpers _seasonalHelpers;
    private readonly Mock<ILogger<BoatSimilarityManager>> _mockLogger;
    private readonly BoatSimilarityManager _sut;

    public BoatSimilarityManagerTests()
    {
        _mockDistributedCache = new Mock<IDistributedCache>();
        _mockSemanticHealth = new Mock<ISemanticServiceHealthClient>();
        _mockSemanticSearch = new Mock<ISemanticSearchClient>();
        _mockClusterMembership = new Mock<IClusterMembershipRepository>();
        _mockClusterMembership
            .Setup(x => x.GetClusterKeysForBoatsAsync(It.IsAny<IEnumerable<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, ClusterMembership>());

        // Semantic service unavailable by default so the test exercises the
        // local-scoring fallback path rather than the embedding short-circuit.
        _mockSemanticHealth.Setup(x => x.IsServiceReadyAsync()).ReturnsAsync(false);

        _seasonalHelpers = new RecommendationSeasonalHelpers(DbContext, CreateMockLogger<RecommendationSeasonalHelpers>().Object);
        _mockLogger = CreateMockLogger<BoatSimilarityManager>();

        _sut = new BoatSimilarityManager(
            DbContext,
            _mockDistributedCache.Object,
            _mockSemanticHealth.Object,
            _mockSemanticSearch.Object,
            _mockClusterMembership.Object,
            _seasonalHelpers,
            _mockLogger.Object);
    }

    [Fact]
    public async Task FindSimilarBoatsAsync_WithValidBoatId_ShouldReturnSimilarBoats()
    {
        var targetBoat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        var similarBoat1 = TestFixtures.CreateTestBoatListing(2, "Catalina", 80000m);
        var similarBoat2 = TestFixtures.CreateTestBoatListing(3, "Hunter", 70000m);
        targetBoat.IsActive = true;
        similarBoat1.IsActive = true;
        similarBoat2.IsActive = true;

        await DbContext.BoatListings.AddRangeAsync(targetBoat, similarBoat1, similarBoat2);
        await DbContext.SaveChangesAsync();

        _mockDistributedCache.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var result = await _sut.FindSimilarBoatsAsync(1, 2);

        // Assert - Should return similar boats (up to maxResults of 2), not empty
        Assert.NotNull(result);
        Assert.NotEmpty(result);
        Assert.True(result.Count <= 2, $"Should return at most 2 results, got {result.Count}");
    }

    [Fact]
    public async Task FindSimilarBoatsAsync_WithNonExistentBoat_ShouldReturnEmptyList()
    {
        _mockDistributedCache.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var result = await _sut.FindSimilarBoatsAsync(999, 10);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task FindSimilarBoatsAsync_WithCachedResult_ShouldReturnCachedData()
    {
        var cachedBoats = new List<SimilarBoat>
        {
            new() { BoatId = 1, Title = "Cached Similar Boat", SimilarityScore = 95 }
        };
        var cachedJson = System.Text.Json.JsonSerializer.Serialize(cachedBoats);

        _mockDistributedCache.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(System.Text.Encoding.UTF8.GetBytes(cachedJson));

        var result = await _sut.FindSimilarBoatsAsync(1, 10);

        Assert.Single(result);
        Assert.Equal("Cached Similar Boat", result[0].Title);
    }
}
