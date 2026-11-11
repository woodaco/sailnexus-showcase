using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Analytics;

[Trait("Category", "Unit")]
public sealed class MarketFilterManagerTests : IDisposable
{
    private readonly SailboatNexusContext _db;

    public MarketFilterManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"MarketFilter_{Guid.NewGuid()}")
            .Options;
        _db = new SailboatNexusContext(options);

        // Seed two listings with distinct Makes so filtering is observable.
        _db.BoatListings.AddRange(
            new BoatListing
            {
                Title = "Beneteau 34",
                SourceUrl = "https://test.com/beneteau",
                Source = "Test",
                Make = "Beneteau",
                Model = "34",
                Price = 45_000m,
                BoatType = "Sailboat",
                City = "San Diego",
                State = "CA",
                IsActive = true,
                IsDeleted = false,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow,
            },
            new BoatListing
            {
                Title = "Catalina 310",
                SourceUrl = "https://test.com/catalina",
                Source = "Test",
                Make = "Catalina",
                Model = "310",
                Price = 35_000m,
                BoatType = "Sailboat",
                City = "San Diego",
                State = "CA",
                IsActive = true,
                IsDeleted = false,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow,
            });
        _db.SaveChanges();
    }

    // --- CompetitiveAnalysisManager: Make filter ---

    [Fact]
    public async Task GetCompetitiveAnalysis_WithMakeFilter_ReturnsOnlyMatchingListings()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SemanticDto.CompetitiveAnalysisDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SemanticDto.CompetitiveAnalysisDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var manager = new CompetitiveAnalysisManager(_db, Mock.Of<ILogger<CompetitiveAnalysisManager>>(), cache.Object);

        // Both seeded listings share Source="Test", so they collapse into one
        // competitor group — the observable effect of the Make filter is on
        // TotalListings, not the number of groups.
        var unfiltered = await manager.GetCompetitiveAnalysisAsync(new CompetitiveAnalysisRequest());
        Assert.Single(unfiltered.Competitors);
        Assert.Equal(2, unfiltered.Competitors[0].Metrics.TotalListings);

        // Filtered by Make = "Beneteau": only the $45k Beneteau survives.
        var filtered = await manager.GetCompetitiveAnalysisAsync(new CompetitiveAnalysisRequest { Make = "Beneteau" });
        Assert.Single(filtered.Competitors);
        Assert.Equal(1, filtered.Competitors[0].Metrics.TotalListings);
        Assert.Equal(45_000m, filtered.Competitors[0].Metrics.AveragePrice);
    }

    // --- MarketDemandManager: MinPrice filter ---

    [Fact]
    public async Task GetDemandAnalysis_WithMinPriceFilter_ExcludesLowerListings()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<DemandAnalysisDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<DemandAnalysisDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var manager = new MarketDemandManager(_db, Mock.Of<ILogger<MarketDemandManager>>(), cache.Object);

        // Unfiltered: both listings are active.
        var unfiltered = await manager.GetDemandAnalysisAsync(new DemandAnalysisRequest());
        Assert.Equal(2, unfiltered.ActiveListings);

        // MinPrice = 40_000 excludes the Catalina ($35k) → only Beneteau ($45k) remains.
        var filtered = await manager.GetDemandAnalysisAsync(new DemandAnalysisRequest { MinPrice = 40_000m });
        Assert.Equal(1, filtered.ActiveListings);
    }

    // --- MarketOpportunitiesManager: Budget filter ---

    [Fact]
    public async Task GetMarketOpportunities_WithBudgetFarFromPrices_ReturnsNoOpportunitiesFound()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<MarketOpportunityDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<MarketOpportunityDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var manager = new MarketOpportunitiesManager(_db, Mock.Of<ILogger<MarketOpportunitiesManager>>(), cache.Object);

        // Budget = $100k → price band [$80k, $120k]. Neither $45k nor $35k listing falls in this band.
        var result = await manager.GetMarketOpportunitiesAsync(new MarketOpportunityRequest { Budget = 100_000m });
        Assert.Equal("No Opportunities Found", result.OpportunityType);
    }

    public void Dispose() => _db.Dispose();
}
