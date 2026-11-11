using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

[Trait("Category", "Unit")]
public sealed class MarketOpportunitiesManagerTests : IDisposable
{
    private readonly SailboatNexusContext _db;
    private readonly MarketOpportunitiesManager _manager;

    public MarketOpportunitiesManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"MarketOpportunities_{Guid.NewGuid()}")
            .Options;
        _db = new SailboatNexusContext(options);

        // Pass-through cache: the factory always runs so the test exercises
        // the real query + scoring path rather than a canned value.
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<MarketOpportunityDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<MarketOpportunityDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        _manager = new MarketOpportunitiesManager(_db, Mock.Of<ILogger<MarketOpportunitiesManager>>(), cache.Object);
    }

    private static BoatListing Listing(int id, decimal price, string make = "Catalina", string model = "34")
        => new()
        {
            Id = id,
            Title = $"{make} {model} #{id}",
            Make = make,
            Model = model,
            Year = 2005,
            LengthOverall = 34.0m,
            Price = price,
            SourceUrl = $"https://test.com/boat/{id}",
            Source = "Test Source",
            FirstSeenDate = DateTime.UtcNow.AddDays(-10),
            LastUpdatedDate = DateTime.UtcNow.AddDays(-1),
        };

    [Fact]
    public async Task GetMarketOpportunities_WhenNothingIsUndervalued_ReturnsMarketObservation()
    {
        // Comparable boats within a few percent of each other: no listing is
        // more than 10% under its peers' average, so the candidate list is
        // empty. This used to throw from MaxBy on the empty list → 500.
        _db.BoatListings.AddRange(Listing(1, 50_000m), Listing(2, 51_000m), Listing(3, 52_000m));
        await _db.SaveChangesAsync();

        var result = await _manager.GetMarketOpportunitiesAsync(new MarketOpportunityRequest());

        Assert.Equal("Market Observation", result.OpportunityType);
        Assert.Contains("3 boats", result.Description);
        Assert.Equal(0m, result.PotentialValue);
    }

    [Fact]
    public async Task GetMarketOpportunities_WithAnUndervaluedListing_ReturnsIt()
    {
        _db.BoatListings.AddRange(Listing(1, 30_000m), Listing(2, 60_000m), Listing(3, 62_000m));
        await _db.SaveChangesAsync();

        var result = await _manager.GetMarketOpportunitiesAsync(new MarketOpportunityRequest());

        Assert.Equal("Undervalued Listing", result.OpportunityType);
        Assert.Contains("$30,000", result.Description);
        Assert.Equal(31_000m, result.PotentialValue); // avg(60k, 62k) − 30k
    }

    [Fact]
    public async Task GetMarketOpportunities_WithNoMatchingListings_ReportsNoneFound()
    {
        var result = await _manager.GetMarketOpportunitiesAsync(new MarketOpportunityRequest { Category = "Catamaran" });

        Assert.Equal("No Opportunities Found", result.OpportunityType);
    }

    public void Dispose() => _db.Dispose();
}
