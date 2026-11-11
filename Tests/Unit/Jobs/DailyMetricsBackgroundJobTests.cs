using Moq;
using SailNexus.Jobs;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for DailyMetricsBackgroundJob covering daily metrics computation,
/// backfill logic, gap filling, and metric calculations from BoatListings and PriceHistories.
/// </summary>
public class DailyMetricsBackgroundJobTests : TestBase
{
    private readonly Mock<ILogger<DailyMetricsBackgroundJob>> _mockLogger;
    private readonly DailyMetricsBackgroundJob _sut;

    public DailyMetricsBackgroundJobTests()
    {
        _mockLogger = CreateMockLogger<DailyMetricsBackgroundJob>();

        _sut = new DailyMetricsBackgroundJob(
            DbContext,
            _mockLogger.Object,
            new Mock<SailNexus.Services.Analytics.IAnalyticsCacheInvalidator>().Object
        );
    }

    #region ComputeDailyMetricsAsync - Empty Table / Backfill Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_CreatesMetricsForTodayWhenTableIsEmpty()
    {
        // Arrange - empty DailyMetrics table, add a listing so metrics are non-trivial
        var today = DateTime.UtcNow.Date;
        DbContext.BoatListings.Add(CreateBoatListing(1, price: 50000m, firstSeen: today.AddDays(-10)));
        await DbContext.SaveChangesAsync();

        await _sut.ComputeDailyMetricsAsync();

        // Assert - should backfill 90 days worth of metrics (from today-90 to today inclusive)
        var allMetrics = DbContext.DailyMetrics.ToList();
        Assert.NotEmpty(allMetrics);
        // Should contain today's date
        Assert.Contains(allMetrics, m => m.Date == today);
        // Should contain the backfill start date
        Assert.Contains(allMetrics, m => m.Date == today.AddDays(-90));
        // Total count should be 91 days (90 days back + today)
        Assert.Equal(91, allMetrics.Count);
    }

    #endregion

    #region ComputeDailyMetricsAsync - Already Up To Date Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_SkipsIfMetricsAlreadyUpToDate()
    {
        // Arrange - add a metric for today so the job sees it as up to date
        var today = DateTime.UtcNow.Date;
        DbContext.DailyMetrics.Add(new DailyMetrics
        {
            Date = today,
            TotalListings = 100,
            NewListings = 5,
            PriceChanges = 2,
            AveragePrice = 60000m,
            AverageLength = 35.0m
        });
        await DbContext.SaveChangesAsync();

        var countBefore = DbContext.DailyMetrics.Count();

        await _sut.ComputeDailyMetricsAsync();

        // Assert - no new rows should be added
        var countAfter = DbContext.DailyMetrics.Count();
        Assert.Equal(countBefore, countAfter);
    }

    #endregion

    #region ComputeDailyMetricsAsync - Gap Filling Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_FillsGapsBetweenLastDateAndToday()
    {
        // Arrange - add a metric 3 days ago, leaving a gap of 2 days + today
        var today = DateTime.UtcNow.Date;
        var threeDaysAgo = today.AddDays(-3);

        DbContext.DailyMetrics.Add(new DailyMetrics
        {
            Date = threeDaysAgo,
            TotalListings = 80,
            NewListings = 3,
            PriceChanges = 1,
            AveragePrice = 45000m,
            AverageLength = 30.0m
        });
        await DbContext.SaveChangesAsync();

        await _sut.ComputeDailyMetricsAsync();

        // Assert - should fill days: -2, -1, and today (3 new rows)
        var allMetrics = DbContext.DailyMetrics.OrderBy(m => m.Date).ToList();
        Assert.Equal(4, allMetrics.Count); // original + 3 gap days
        Assert.Contains(allMetrics, m => m.Date == threeDaysAgo);
        Assert.Contains(allMetrics, m => m.Date == today.AddDays(-2));
        Assert.Contains(allMetrics, m => m.Date == today.AddDays(-1));
        Assert.Contains(allMetrics, m => m.Date == today);
    }

    #endregion

    #region ComputeDailyMetricsAsync - New Listings Count Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_CorrectlyCountsNewListingsByFirstSeenDate()
    {
        // Arrange - add listings with specific FirstSeenDate values
        var today = DateTime.UtcNow.Date;
        var yesterday = today.AddDays(-1);

        // 2 listings first seen yesterday
        DbContext.BoatListings.Add(CreateBoatListing(1, price: 30000m, firstSeen: yesterday));
        DbContext.BoatListings.Add(CreateBoatListing(2, price: 40000m, firstSeen: yesterday));

        // 1 listing first seen today
        DbContext.BoatListings.Add(CreateBoatListing(3, price: 50000m, firstSeen: today));

        // 1 listing first seen 5 days ago (should not count as new for yesterday or today)
        DbContext.BoatListings.Add(CreateBoatListing(4, price: 60000m, firstSeen: today.AddDays(-5)));

        // Seed existing metric for 2 days ago so gap filling starts from yesterday
        DbContext.DailyMetrics.Add(new DailyMetrics
        {
            Date = today.AddDays(-2),
            TotalListings = 1,
            NewListings = 0,
            PriceChanges = 0,
            AveragePrice = 0m,
            AverageLength = 0m
        });
        await DbContext.SaveChangesAsync();

        await _sut.ComputeDailyMetricsAsync();

        var yesterdayMetrics = DbContext.DailyMetrics.First(m => m.Date == yesterday);
        Assert.Equal(2, yesterdayMetrics.NewListings);

        var todayMetrics = DbContext.DailyMetrics.First(m => m.Date == today);
        Assert.Equal(1, todayMetrics.NewListings);
    }

    #endregion

    #region ComputeDailyMetricsAsync - Price Changes Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_CorrectlyCountsPriceChangesFromPriceHistory()
    {
        var today = DateTime.UtcNow.Date;
        var yesterday = today.AddDays(-1);

        var listing = CreateBoatListing(1, price: 50000m, firstSeen: today.AddDays(-10));
        DbContext.BoatListings.Add(listing);
        await DbContext.SaveChangesAsync();

        // 3 price changes yesterday
        DbContext.PriceHistories.Add(new PriceHistory { BoatListingId = listing.Id, Price = 48000m, RecordedDate = yesterday.AddHours(8) });
        DbContext.PriceHistories.Add(new PriceHistory { BoatListingId = listing.Id, Price = 47000m, RecordedDate = yesterday.AddHours(14) });
        DbContext.PriceHistories.Add(new PriceHistory { BoatListingId = listing.Id, Price = 46000m, RecordedDate = yesterday.AddHours(20) });

        // 1 price change today
        DbContext.PriceHistories.Add(new PriceHistory { BoatListingId = listing.Id, Price = 45000m, RecordedDate = today.AddHours(9) });

        // Seed existing metric for 2 days ago
        DbContext.DailyMetrics.Add(new DailyMetrics
        {
            Date = today.AddDays(-2),
            TotalListings = 1,
            NewListings = 0,
            PriceChanges = 0,
            AveragePrice = 50000m,
            AverageLength = 0m
        });
        await DbContext.SaveChangesAsync();

        await _sut.ComputeDailyMetricsAsync();

        var yesterdayMetrics = DbContext.DailyMetrics.First(m => m.Date == yesterday);
        Assert.Equal(3, yesterdayMetrics.PriceChanges);

        var todayMetrics = DbContext.DailyMetrics.First(m => m.Date == today);
        Assert.Equal(1, todayMetrics.PriceChanges);
    }

    #endregion

    #region ComputeDailyMetricsAsync - Average Price Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_ComputesCorrectAveragePrice()
    {
        var today = DateTime.UtcNow.Date;

        // Three active listings with known prices (Price > 0 required for average)
        DbContext.BoatListings.Add(CreateBoatListing(1, price: 30000m, firstSeen: today.AddDays(-5)));
        DbContext.BoatListings.Add(CreateBoatListing(2, price: 60000m, firstSeen: today.AddDays(-3)));
        DbContext.BoatListings.Add(CreateBoatListing(3, price: 90000m, firstSeen: today.AddDays(-1)));

        // A listing with price 0 should be excluded from average
        DbContext.BoatListings.Add(CreateBoatListing(4, price: 0m, firstSeen: today.AddDays(-2)));

        // A deleted listing should be excluded entirely
        var deletedListing = CreateBoatListing(5, price: 200000m, firstSeen: today.AddDays(-4));
        deletedListing.IsDeleted = true;
        DbContext.BoatListings.Add(deletedListing);

        // Seed existing metric for 2 days ago
        DbContext.DailyMetrics.Add(new DailyMetrics
        {
            Date = today.AddDays(-2),
            TotalListings = 0,
            NewListings = 0,
            PriceChanges = 0,
            AveragePrice = 0m,
            AverageLength = 0m
        });
        await DbContext.SaveChangesAsync();

        await _sut.ComputeDailyMetricsAsync();

        // Assert - today's average should be (30000 + 60000 + 90000) / 3 = 60000
        var todayMetrics = DbContext.DailyMetrics.First(m => m.Date == today);
        Assert.Equal(60000m, todayMetrics.AveragePrice);
    }

    #endregion

    #region ComputeDailyMetricsAsync - No Listings Tests

    [Fact]
    public async Task ComputeDailyMetricsAsync_HandlesNoListingsGracefully()
    {
        // Arrange - no boat listings at all, DailyMetrics table empty triggers backfill
        // Since there are no listings, metrics should have zero values

        await _sut.ComputeDailyMetricsAsync();

        // Assert - metrics should be created (backfill) but with zero values
        var today = DateTime.UtcNow.Date;
        var todayMetrics = DbContext.DailyMetrics.FirstOrDefault(m => m.Date == today);
        Assert.NotNull(todayMetrics);
        Assert.Equal(0, todayMetrics.TotalListings);
        Assert.Equal(0, todayMetrics.NewListings);
        Assert.Equal(0, todayMetrics.PriceChanges);
        Assert.Equal(0m, todayMetrics.AveragePrice);
        Assert.Equal(0m, todayMetrics.AverageLength);
    }

    #endregion

    #region Helper Methods

    private static BoatListing CreateBoatListing(
        int id,
        decimal price,
        DateTime firstSeen,
        DateTime? soldDate = null,
        decimal? lengthOverall = null)
    {
        return new BoatListing
        {
            Title = $"Test Boat {id}",
            SourceUrl = $"https://example.com/boats/{id}",
            Source = "TestSource",
            Make = "TestMake",
            Model = "TestModel",
            Price = price,
            FirstSeenDate = firstSeen,
            SoldDate = soldDate,
            LengthOverall = lengthOverall ?? 35.0m,
            IsDeleted = false,
            IsActive = true
        };
    }

    #endregion
}
