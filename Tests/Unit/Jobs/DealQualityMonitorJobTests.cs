using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for DealQualityMonitorJob
/// </summary>
public class DealQualityMonitorJobTests : TestBase
{
    private readonly Mock<IDealQualityAnalyzer> _mockDealQuality;
    private readonly Mock<IHubContext<RecommendationHub>> _mockHubContext;
    private readonly Mock<IClientProxy> _mockRecommendationsGroupProxy;
    private readonly Mock<ILogger<DealQualityMonitorJob>> _mockLogger;
    private readonly DealQualityMonitorJob _sut;

    public DealQualityMonitorJobTests()
    {
        _mockDealQuality = new Mock<IDealQualityAnalyzer>();
        _mockHubContext = MockHelpers.CreateHubContext<RecommendationHub>();

        // Set up a dedicated proxy for the "recommendations" group so we can verify
        // that the job sends to the correct group name, not just any group
        _mockRecommendationsGroupProxy = new Mock<IClientProxy>();
        var mockClients = Mock.Get(_mockHubContext.Object.Clients);
        mockClients.Setup(c => c.Group("recommendations")).Returns(_mockRecommendationsGroupProxy.Object);

        _mockLogger = CreateMockLogger<DealQualityMonitorJob>();

        // W7-10: IServiceDiscoveryService dependency removed — DealQualityAnalyzer
        // no longer calls the LLM, so the LLM-readiness wait was vestigial.
        _sut = new DealQualityMonitorJob(
            DbContext,
            _mockDealQuality.Object,
            _mockHubContext.Object,
            new Mock<SailNexus.Services.Analytics.IAnalyticsCacheInvalidator>().Object,
            new Mock<SailNexus.Services.DomainEvents.ICatalogDomainEventPublisher>().Object,
            new Mock<SailNexus.Services.DomainEvents.IOutboxNotifier>().Object,
            _mockLogger.Object
        );
    }

    #region MonitorPriceChangesAsync Tests

    [Fact]
    public async Task MonitorPriceChangesAsync_WithNoPriceChanges_ShouldReturnEarly()
    {
        // Arrange - no price histories

        await _sut.MonitorPriceChangesAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No recent price changes");
        _mockDealQuality.Verify(
            x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task MonitorPriceChangesAsync_WithSignificantPriceDrop_ShouldBroadcastAlert()
    {
        // Arrange
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);

        // Add price history showing a 10% drop (significant)
        var currentPrice = new PriceHistory
        {
            Id = 1,
            BoatListingId = boat.Id,
            Price = 67500m, // 10% drop
            RecordedDate = DateTime.UtcNow.AddMinutes(-30)
        };
        var previousPrice = new PriceHistory
        {
            Id = 2,
            BoatListingId = boat.Id,
            Price = 75000m,
            RecordedDate = DateTime.UtcNow.AddDays(-1)
        };
        await DbContext.PriceHistories.AddRangeAsync(currentPrice, previousPrice);
        await DbContext.SaveChangesAsync();

        var dealQuality = new DealQualityScore
        {
            OverallScore = 90m,
            PriceScore = 95m,
            MarketScore = 85m,
            Recommendation = "Excellent deal"
        };
        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(boat.Id, It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(dealQuality);

        // Act
        await _sut.MonitorPriceChangesAsync();

        // Assert - Verify alerts were sent to the "recommendations" group specifically
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "PriceDropAlert",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "HotDealAlert",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.AtLeastOnce); // 90 >= 85 threshold
    }

    [Fact]
    public async Task MonitorPriceChangesAsync_WithMinorPriceChange_ShouldNotBroadcast()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);

        // Add price history showing a 2% drop (not significant)
        var currentPrice = new PriceHistory
        {
            Id = 1,
            BoatListingId = boat.Id,
            Price = 73500m, // 2% drop
            RecordedDate = DateTime.UtcNow.AddMinutes(-30)
        };
        var previousPrice = new PriceHistory
        {
            Id = 2,
            BoatListingId = boat.Id,
            Price = 75000m,
            RecordedDate = DateTime.UtcNow.AddDays(-1)
        };
        await DbContext.PriceHistories.AddRangeAsync(currentPrice, previousPrice);
        await DbContext.SaveChangesAsync();

        await _sut.MonitorPriceChangesAsync();

        // Assert - No alert should be sent for minor price changes
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "PriceDropAlert",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task MonitorPriceChangesAsync_WithInactiveListing_ShouldSkip()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.IsActive = false; // Inactive
        await DbContext.BoatListings.AddAsync(boat);

        var currentPrice = new PriceHistory
        {
            Id = 1,
            BoatListingId = boat.Id,
            Price = 65000m, // Significant drop
            RecordedDate = DateTime.UtcNow.AddMinutes(-30)
        };
        var previousPrice = new PriceHistory
        {
            Id = 2,
            BoatListingId = boat.Id,
            Price = 75000m,
            RecordedDate = DateTime.UtcNow.AddDays(-1)
        };
        await DbContext.PriceHistories.AddRangeAsync(currentPrice, previousPrice);
        await DbContext.SaveChangesAsync();

        await _sut.MonitorPriceChangesAsync();

        _mockDealQuality.Verify(
            x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task MonitorPriceChangesAsync_WhenAnalysisThrows_ShouldContinueWithOtherBoats()
    {
        var boat1 = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat1.IsActive = true;
        var boat2 = TestFixtures.CreateTestBoatListing(2, "Beneteau", 85000m);
        boat2.IsActive = true;
        await DbContext.BoatListings.AddRangeAsync(boat1, boat2);

        // Add significant price drops for both
        await DbContext.PriceHistories.AddRangeAsync(
            new PriceHistory { Id = 1, BoatListingId = 1, Price = 65000m, RecordedDate = DateTime.UtcNow.AddMinutes(-30) },
            new PriceHistory { Id = 2, BoatListingId = 1, Price = 75000m, RecordedDate = DateTime.UtcNow.AddDays(-1) },
            new PriceHistory { Id = 3, BoatListingId = 2, Price = 75000m, RecordedDate = DateTime.UtcNow.AddMinutes(-30) },
            new PriceHistory { Id = 4, BoatListingId = 2, Price = 85000m, RecordedDate = DateTime.UtcNow.AddDays(-1) }
        );
        await DbContext.SaveChangesAsync();

        var callCount = 0;
        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 1)
                    throw new Exception("Analysis failed");
                return Task.FromResult(new DealQualityScore { OverallScore = 80m });
            });

        await _sut.MonitorPriceChangesAsync();

        // Assert - should have processed both boats
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "Failed to process price change");
    }

    #endregion

    #region IdentifyHotDealsAsync Tests

    [Fact]
    public async Task IdentifyHotDealsAsync_WithNoHotDeals_ShouldLogAndReturn()
    {
        // Arrange - no high-scoring boats

        await _sut.IdentifyHotDealsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No hot deals found");
    }

    [Fact]
    public async Task IdentifyHotDealsAsync_WithHotDeals_ShouldBroadcast()
    {
        var hotDealBoat = TestFixtures.CreateTestBoatListing(1, "Catalina", 60000m);
        hotDealBoat.IsActive = true;
        hotDealBoat.DealScore = 90m; // Above threshold of 85
        await DbContext.BoatListings.AddAsync(hotDealBoat);
        await DbContext.SaveChangesAsync();

        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(1, It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DealQualityScore
            {
                OverallScore = 90m,
                PriceScore = 95m,
                MarketScore = 85m,
                Recommendation = "Hot deal!"
            });

        await _sut.IdentifyHotDealsAsync();

        // Assert - Verify alert sent to "recommendations" group specifically
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "HotDealsUpdate",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Broadcast");
    }

    [Fact]
    public async Task IdentifyHotDealsAsync_ShouldLimitTo10Deals()
    {
        // Arrange - create more than 10 high-scoring boats
        for (int i = 1; i <= 15; i++)
        {
            var boat = TestFixtures.CreateTestBoatListing(i, "Catalina", 50000m + i * 1000);
            boat.IsActive = true;
            boat.DealScore = 90m;
            await DbContext.BoatListings.AddAsync(boat);
        }
        await DbContext.SaveChangesAsync();

        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DealQualityScore { OverallScore = 90m });

        await _sut.IdentifyHotDealsAsync();

        // Assert - should only analyze top 10
        _mockDealQuality.Verify(
            x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()),
            Times.Exactly(10));
    }

    [Fact]
    public async Task IdentifyHotDealsAsync_WhenAnalysisShowsLowerScore_ShouldNotInclude()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 60000m);
        boat.IsActive = true;
        boat.DealScore = 90m; // Initial high score
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        // Fresh analysis shows lower score
        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(1, It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DealQualityScore { OverallScore = 70m }); // Below threshold

        await _sut.IdentifyHotDealsAsync();

        // Assert - should not broadcast since fresh analysis is below threshold
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "HotDealsUpdate",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    #endregion

    #region UpdateAllDealScoresAsync Tests

    [Fact]
    public async Task UpdateAllDealScoresAsync_WithNoActiveListings_ShouldComplete()
    {
        // Arrange - no active listings

        await _sut.UpdateAllDealScoresAsync(CancellationToken.None);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Updating deal scores for 0 active listings");
    }

    [Fact]
    public async Task UpdateAllDealScoresAsync_ShouldUpdateAllActiveListings()
    {
        var boats = TestFixtures.CreateTestBoatListings(5);
        foreach (var boat in boats)
        {
            boat.IsActive = true;
            boat.DealScore = 50m; // Initial score
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DealQualityScore { OverallScore = 75m });

        await _sut.UpdateAllDealScoresAsync(CancellationToken.None);

        _mockDealQuality.Verify(
            x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()),
            Times.Exactly(5));
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed deal score update: 5 updated");
    }

    [Fact]
    public async Task UpdateAllDealScoresAsync_ShouldProcessInBatches()
    {
        // Arrange - create more boats than batch size (50)
        var boats = new List<BoatListing>();
        for (int i = 1; i <= 75; i++)
        {
            var boat = TestFixtures.CreateTestBoatListing(i, "Catalina", 50000m + i * 1000);
            boat.IsActive = true;
            boats.Add(boat);
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DealQualityScore { OverallScore = 75m });

        await _sut.UpdateAllDealScoresAsync(CancellationToken.None);

        _mockDealQuality.Verify(
            x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()),
            Times.Exactly(75));
    }

    [Fact]
    public async Task UpdateAllDealScoresAsync_WhenAnalysisFails_ShouldContinue()
    {
        var boats = TestFixtures.CreateTestBoatListings(3);
        foreach (var boat in boats)
        {
            boat.IsActive = true;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        var callCount = 0;
        _mockDealQuality
            .Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<UserPreferences>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 2)
                    throw new Exception("Analysis failed");
                return Task.FromResult(new DealQualityScore { OverallScore = 75m });
            });

        await _sut.UpdateAllDealScoresAsync(CancellationToken.None);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "2 updated, 1 errors");
    }

    #endregion

    #region MonitorStaleListingsAsync Tests

    [Fact]
    public async Task MonitorStaleListingsAsync_WithNoStaleListings_ShouldLogAndReturn()
    {
        // Arrange - no stale listings (all recent)
        var recentBoat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        recentBoat.IsActive = true;
        recentBoat.FirstSeenDate = DateTime.UtcNow.AddDays(-30); // Recent
        await DbContext.BoatListings.AddAsync(recentBoat);
        await DbContext.SaveChangesAsync();

        await _sut.MonitorStaleListingsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No stale listings found");
    }

    [Fact]
    public async Task MonitorStaleListingsAsync_WithStaleListings_ShouldBroadcast()
    {
        var staleBoat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        staleBoat.IsActive = true;
        staleBoat.FirstSeenDate = DateTime.UtcNow.AddDays(-100); // Over 90 days old
        staleBoat.DealScore = 60m;
        await DbContext.BoatListings.AddAsync(staleBoat);
        await DbContext.SaveChangesAsync();

        await _sut.MonitorStaleListingsAsync();

        // Assert - Verify stale listing update sent to "recommendations" group
        _mockRecommendationsGroupProxy.Verify(
            x => x.SendCoreAsync(
                "StaleListingsUpdate",
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task MonitorStaleListingsAsync_WithRecentPriceChange_ShouldExclude()
    {
        var staleBoatWithPriceChange = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        staleBoatWithPriceChange.IsActive = true;
        staleBoatWithPriceChange.FirstSeenDate = DateTime.UtcNow.AddDays(-100); // Old
        await DbContext.BoatListings.AddAsync(staleBoatWithPriceChange);

        // Add recent price change
        var priceHistory = new PriceHistory
        {
            Id = 1,
            BoatListingId = 1,
            Price = 70000m,
            RecordedDate = DateTime.UtcNow.AddDays(-15) // Within 30 days
        };
        await DbContext.PriceHistories.AddAsync(priceHistory);
        await DbContext.SaveChangesAsync();

        await _sut.MonitorStaleListingsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No stale listings found");
    }

    #endregion

    #region NotifyWatchersOfDealChangeAsync Tests

    [Fact]
    public async Task NotifyWatchersOfDealChangeAsync_WithNoWatchers_ShouldLogAndReturn()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        var dealQuality = new DealQualityScore { OverallScore = 85m };

        await _sut.NotifyWatchersOfDealChangeAsync(1, dealQuality);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "No users watching boat 1");
    }

    [Fact]
    public async Task NotifyWatchersOfDealChangeAsync_WithWatchers_ShouldNotifyAll()
    {
        // Arrange
        var users = TestFixtures.CreateTestUsers(3);
        await DbContext.Users.AddRangeAsync(users);

        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        await DbContext.BoatListings.AddAsync(boat);

        // Add watchers
        foreach (var user in users)
        {
            await DbContext.UserInteractions.AddAsync(new Models.Analytics.UserInteraction
            {
                UserId = user.Id,
                User = user,
                BoatListingId = boat.Id,
                InteractionType = "favorite",
                InteractionDate = DateTime.UtcNow
            });
        }
        await DbContext.SaveChangesAsync();

        var dealQuality = new DealQualityScore
        {
            OverallScore = 90m,
            MarketScore = 85m,
            Recommendation = "Great deal"
        };

        // Act
        await _sut.NotifyWatchersOfDealChangeAsync(1, dealQuality);

        // Assert
        _mockHubContext.Verify(
            x => x.Clients.Group(It.Is<string>(s => s.StartsWith("user-"))).SendCoreAsync(
                "WatchedBoatDealUpdate",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(3));
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "Notified 3 users watching boat 1");
    }

    [Fact]
    public async Task NotifyWatchersOfDealChangeAsync_WhenBoatNotFound_ShouldReturn()
    {
        var user = TestFixtures.CreateTestUser(1);
        await DbContext.Users.AddAsync(user);

        await DbContext.UserInteractions.AddAsync(new Models.Analytics.UserInteraction
        {
            UserId = user.Id,
            User = user,
            BoatListingId = 999, // Non-existent boat
            InteractionType = "favorite",
            InteractionDate = DateTime.UtcNow
        });
        await DbContext.SaveChangesAsync();

        var dealQuality = new DealQualityScore { OverallScore = 85m };

        await _sut.NotifyWatchersOfDealChangeAsync(999, dealQuality);

        // Assert - should not notify since boat doesn't exist
        _mockHubContext.Verify(
            x => x.Clients.Group(It.IsAny<string>()).SendCoreAsync(
                "WatchedBoatDealUpdate",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task NotifyWatchersOfDealChangeAsync_WhenHubThrows_ShouldLogWarning()
    {
        var user = TestFixtures.CreateTestUser(1);
        await DbContext.Users.AddAsync(user);

        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        await DbContext.BoatListings.AddAsync(boat);

        await DbContext.UserInteractions.AddAsync(new Models.Analytics.UserInteraction
        {
            UserId = user.Id,
            User = user,
            BoatListingId = boat.Id,
            InteractionType = "watch",
            InteractionDate = DateTime.UtcNow
        });
        await DbContext.SaveChangesAsync();

        _mockHubContext
            .Setup(x => x.Clients.Group(It.IsAny<string>()))
            .Throws(new Exception("SignalR error"));

        var dealQuality = new DealQualityScore { OverallScore = 85m };

        // Act - should not throw
        await _sut.NotifyWatchersOfDealChangeAsync(1, dealQuality);

        // Assert - per-user broadcast errors are caught by the inner try/catch
        // and logged individually so a single failure doesn't abort the whole job.
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Failed to broadcast deal update");
    }

    #endregion
}
