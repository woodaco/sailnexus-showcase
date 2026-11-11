using Microsoft.Extensions.Options;
using Moq;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Alerts;
using SailNexus.Models.Configuration;
using SailNexus.Models;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

public class WatchedBoatRescrapeManagerTests : TestBase
{
    private readonly Mock<IWatchedBoatPriorityEngine> _mockEngine;
    private readonly Mock<IPythonScraperBoatScrapingService> _mockPythonService;
    private readonly Mock<ILogger<WatchedBoatRescrapeManager>> _mockLogger;
    private readonly WatchedBoatRescrapeSettings _settings;
    private readonly WatchedBoatRescrapeManager _sut;

    public WatchedBoatRescrapeManagerTests()
    {
        _mockEngine = new Mock<IWatchedBoatPriorityEngine>();
        _mockPythonService = new Mock<IPythonScraperBoatScrapingService>();
        _mockLogger = CreateMockLogger<WatchedBoatRescrapeManager>();

        _settings = new WatchedBoatRescrapeSettings
        {
            HotWatcherThreshold = 3,
            ColdDaysWithoutActivity = 14,
            HotIntervalMinutes = 240,
            StandardIntervalMinutes = 720,
            ColdIntervalMinutes = 1440,
            MaxBatchSize = 50,
            MaxConcurrentDomains = 3,
            DomainDelayMs = 0, // No delay in tests
            ForceRescrapeMinIntervalMinutes = 30
        };

        var options = Options.Create(_settings);

        _sut = new WatchedBoatRescrapeManager(
            DbContext,
            _mockEngine.Object,
            _mockPythonService.Object,
            options,
            _mockLogger.Object
        );
    }

    #region ProcessWatchedBoatsAsync Tests

    [Fact]
    public async Task ProcessWatchedBoatsAsync_NoWatchedBoats_ReturnsZeroCounts()
    {
        // Arrange - empty database

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(0, result.TotalWatchedListings);
        Assert.Equal(0, result.DueForRescrape);
        Assert.Equal(0, result.DispatchedCount);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_WithFavoritedBoat_IdentifiesWatched()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user = CreateAndSaveUser(1);
        DbContext.UserFavorites.Add(new UserFavorite { UserId = user.Id, BoatListingId = listing.Id });
        await DbContext.SaveChangesAsync();

        SetupEngineDefaults();

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(1, result.TotalWatchedListings);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_WithAlertedBoat_IdentifiesWatched()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user = CreateAndSaveUser(1);
        DbContext.AlertSubscriptions.Add(BuildBoatWatchSubscription(user.Id, listing.Id, active: true));
        await DbContext.SaveChangesAsync();

        SetupEngineDefaults();

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(1, result.TotalWatchedListings);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_InactiveAlert_NotIncluded()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user = CreateAndSaveUser(1);
        DbContext.AlertSubscriptions.Add(BuildBoatWatchSubscription(user.Id, listing.Id, active: false));
        await DbContext.SaveChangesAsync();

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(0, result.TotalWatchedListings);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_DeletedListing_NotIncluded()
    {
        var listing = CreateAndSaveBoatListing(1, isDeleted: true);
        var user = CreateAndSaveUser(1);
        DbContext.UserFavorites.Add(new UserFavorite { UserId = user.Id, BoatListingId = listing.Id });
        await DbContext.SaveChangesAsync();

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(0, result.TotalWatchedListings);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_DueListing_DispatchesScrape()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user = CreateAndSaveUser(1);
        DbContext.UserFavorites.Add(new UserFavorite { UserId = user.Id, BoatListingId = listing.Id });

        // Create the WatchedBoatRescrape scraper config
        DbContext.ScraperConfigurations.Add(new ScraperConfiguration
        {
            Name = "WatchedBoatRescrape",
            Description = "Test",
            TargetUrl = "https://system.internal/watch-rescrape",
            IsActive = false,
            Status = ScraperStatus.Idle
        });
        await DbContext.SaveChangesAsync();

        SetupEngineDefaults(isDue: true);
        _mockPythonService
            .Setup(s => s.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(1, result.DispatchedCount);
        _mockPythonService.Verify(
            s => s.ScrapeBoatListingsAsync(It.Is<ScrapingRequestDto>(r =>
                r.ForceRescrape == true &&
                r.DataType == "boat_listings"
            ), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_NotDueListing_SkipsScrape()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user = CreateAndSaveUser(1);
        DbContext.UserFavorites.Add(new UserFavorite { UserId = user.Id, BoatListingId = listing.Id });
        await DbContext.SaveChangesAsync();

        SetupEngineDefaults(isDue: false);

        var result = await _sut.ProcessWatchedBoatsAsync();

        Assert.Equal(0, result.DueForRescrape);
        Assert.Equal(0, result.DispatchedCount);
        _mockPythonService.Verify(
            s => s.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessWatchedBoatsAsync_MultipleWatchers_AggregatesCount()
    {
        var listing = CreateAndSaveBoatListing(1);
        var user1 = CreateAndSaveUser(1);
        var user2 = CreateAndSaveUser(2);
        var user3 = CreateAndSaveUser(3);

        DbContext.UserFavorites.Add(new UserFavorite { UserId = user1.Id, BoatListingId = listing.Id });
        DbContext.UserFavorites.Add(new UserFavorite { UserId = user2.Id, BoatListingId = listing.Id });
        DbContext.AlertSubscriptions.Add(BuildBoatWatchSubscription(user3.Id, listing.Id, active: true));
        await DbContext.SaveChangesAsync();

        SetupEngineDefaults();

        await _sut.ProcessWatchedBoatsAsync();

        // Assert - verify engine was called with correct watcher count
        _mockEngine.Verify(e => e.CalculatePriorityTier(
            3, // 3 distinct users
            It.IsAny<bool>(),
            It.IsAny<DateTime?>(),
            It.IsAny<WatchPriorityThresholds>()),
            Times.Once);
    }

    #endregion

    #region GetWatchStatusAsync Tests

    [Fact]
    public async Task GetWatchStatusAsync_ExistingListing_ReturnsStatus()
    {
        var listing = CreateAndSaveBoatListing(1);
        listing.LastWatchScrapedAt = DateTime.UtcNow.AddHours(-2);
        listing.NextWatchScrapeAt = DateTime.UtcNow.AddHours(2);
        listing.WatcherCount = 2;
        await DbContext.SaveChangesAsync();

        _mockEngine
            .Setup(e => e.CalculatePriorityTier(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<DateTime?>(), It.IsAny<WatchPriorityThresholds>()))
            .Returns(WatchPriorityTier.Standard);

        var status = await _sut.GetWatchStatusAsync(listing.Id);

        Assert.NotNull(status);
        Assert.Equal(listing.Id, status!.BoatListingId);
        Assert.Equal(2, status.WatcherCount);
        Assert.Equal("Standard", status.PriorityTier);
        Assert.NotNull(status.LastScrapedAt);
        Assert.NotNull(status.NextScrapeAt);
    }

    [Fact]
    public async Task GetWatchStatusAsync_NonexistentListing_ReturnsNull()
    {
        var status = await _sut.GetWatchStatusAsync(99999);
        Assert.Null(status);
    }

    #endregion

    #region ForceRescrapeAsync Tests

    [Fact]
    public async Task ForceRescrapeAsync_ValidListing_Dispatches()
    {
        var listing = CreateAndSaveBoatListing(1);
        DbContext.ScraperConfigurations.Add(new ScraperConfiguration
        {
            Name = "WatchedBoatRescrape",
            Description = "Test",
            TargetUrl = "https://system.internal/watch-rescrape",
            IsActive = false,
            Status = ScraperStatus.Idle
        });
        await DbContext.SaveChangesAsync();

        _mockPythonService
            .Setup(s => s.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var success = await _sut.ForceRescrapeAsync(listing.Id);

        Assert.True(success, "ForceRescrapeAsync must succeed for an active, non-rate-limited listing when the Python scraper accepts the request");
        _mockPythonService.Verify(
            s => s.ScrapeBoatListingsAsync(It.Is<ScrapingRequestDto>(r => r.ForceRescrape), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ForceRescrapeAsync_RecentlyScarped_RateLimits()
    {
        var listing = CreateAndSaveBoatListing(1);
        listing.LastWatchScrapedAt = DateTime.UtcNow.AddMinutes(-5); // Only 5 min ago
        await DbContext.SaveChangesAsync();

        var success = await _sut.ForceRescrapeAsync(listing.Id);

        Assert.False(success, "Listings scraped within the rate-limit window (5 minutes ago) must be rejected by ForceRescrapeAsync");
        _mockPythonService.Verify(
            s => s.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ForceRescrapeAsync_NonexistentListing_ReturnsFalse()
    {
        var success = await _sut.ForceRescrapeAsync(99999);
        Assert.False(success, "ForceRescrapeAsync must return false for a non-existent listing id (99999)");
    }

    [Fact]
    public async Task ForceRescrapeAsync_DeletedListing_ReturnsFalse()
    {
        var listing = CreateAndSaveBoatListing(1, isDeleted: true);
        await DbContext.SaveChangesAsync();

        var success = await _sut.ForceRescrapeAsync(listing.Id);
        Assert.False(success, "Soft-deleted listings (IsDeleted=true) must not be eligible for forced rescrape");
    }

    #endregion

    #region Helpers

    private BoatListing CreateAndSaveBoatListing(int id, bool isDeleted = false)
    {
        var listing = new BoatListing
        {
            Title = $"Test Boat {id}",
            SourceUrl = $"https://boats.com/listing/{id}",
            Source = "boats.com",
            ExternalListingId = $"ext-{id}",
            IsActive = true,
            IsDeleted = isDeleted,
            Price = 50000
        };
        DbContext.BoatListings.Add(listing);
        DbContext.SaveChanges();
        return listing;
    }

    private User CreateAndSaveUser(int id)
    {
        var user = new User
        {
            AspNetUserId = $"aspnet-{id}",
            Email = $"user{id}@test.com",
            DisplayName = $"User {id}"
        };
        DbContext.Users.Add(user);
        DbContext.SaveChanges();
        return user;
    }

    /// <summary>
    /// Build a BoatWatch <see cref="AlertSubscription"/> targeting a specific
    /// listing — the test helper matching the production
    /// <see cref="WatchedBoatRescrapeManager"/> query which reads
    /// <c>CriteriaJson</c> for <c>boatListingId</c>.
    /// </summary>
    private static AlertSubscription BuildBoatWatchSubscription(int userId, int listingId, bool active)
    {
        var criteria = new Models.Alerts.Criteria.BoatWatchCriteria
        {
            BoatListingId = listingId,
            WatchAnyPriceChange = true,
            WatchListingRemoved = true,
            WatchListingReturned = true
        };
        return new AlertSubscription
        {
            UserId = userId,
            Kind = AlertSubscriptionKind.BoatWatch,
            Name = $"Test watch listing {listingId}",
            CriteriaJson = SailNexus.Services.Alerts.CriteriaSerializer.Serialize(criteria),
            IsActive = active,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    private void SetupEngineDefaults(bool isDue = true)
    {
        _mockEngine
            .Setup(e => e.CalculatePriorityTier(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<DateTime?>(), It.IsAny<WatchPriorityThresholds>()))
            .Returns(WatchPriorityTier.Standard);

        _mockEngine
            .Setup(e => e.CalculateNextScrapeTime(It.IsAny<WatchPriorityTier>(), It.IsAny<DateTime?>(), It.IsAny<WatchPriorityThresholds>()))
            .Returns(isDue ? DateTime.UtcNow.AddMinutes(-5) : DateTime.UtcNow.AddHours(5));

        _mockEngine
            .Setup(e => e.IsDueForRescrape(It.IsAny<DateTime?>(), It.IsAny<DateTime>()))
            .Returns(isDue);

        _mockEngine
            .Setup(e => e.GroupByDomain(It.IsAny<List<WatchedBoatPriorityInfo>>(), It.IsAny<int>()))
            .Returns((List<WatchedBoatPriorityInfo> boats, int _) =>
                boats.Count > 0 ? new List<List<WatchedBoatPriorityInfo>> { boats } : new List<List<WatchedBoatPriorityInfo>>());

        _mockEngine
            .Setup(e => e.ExtractDomain(It.IsAny<string>()))
            .Returns("boats.com");
    }

    #endregion
}
