using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Controllers.Analytics;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Analytics;
using SailNexus.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for the AnalyticsController, which delegates to nine narrow
/// analytics manager interfaces (T-0688 Wave C). Previously hit the
/// 14-method god IAnalyticsManager via a single mock; now mocks one narrow
/// interface per endpoint.
/// </summary>
public class AnalyticsManagerTests : TestBase
{
    private readonly Mock<IMarketAlertsManager> _mockAlerts;
    private readonly Mock<ITopPerformersManager> _mockTopPerformers;
    private readonly Mock<IMarketInsightsManager> _mockInsights;
    private readonly Mock<IGrowthForecastManager> _mockForecast;
    private readonly Mock<IMarketStatisticsManager> _mockStatistics;
    private readonly Mock<IDailyMetricsManager> _mockDailyMetrics;
    private readonly Mock<IWatchlistMoversManager> _mockWatchlist;
    private readonly Mock<IUserKpisManager> _mockUserKpis;
    private readonly Mock<IBoatListingDealAnalysisManager> _mockDealAnalysis;
    private readonly Mock<ISegmentFilterResolver> _mockSegmentResolver;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<ILogger<AnalyticsController>> _mockLogger;
    private readonly AnalyticsController _sut;

    public AnalyticsManagerTests()
    {
        _mockAlerts = new Mock<IMarketAlertsManager>();
        _mockTopPerformers = new Mock<ITopPerformersManager>();
        _mockInsights = new Mock<IMarketInsightsManager>();
        _mockForecast = new Mock<IGrowthForecastManager>();
        _mockStatistics = new Mock<IMarketStatisticsManager>();
        _mockDailyMetrics = new Mock<IDailyMetricsManager>();
        _mockWatchlist = new Mock<IWatchlistMoversManager>();
        _mockUserKpis = new Mock<IUserKpisManager>();
        _mockDealAnalysis = new Mock<IBoatListingDealAnalysisManager>();
        _mockSegmentResolver = new Mock<ISegmentFilterResolver>();
        _mockUserService = new Mock<IUserService>();
        _mockLogger = CreateMockLogger<AnalyticsController>();

        var factoryMock = new Mock<IDbContextFactory<SailboatNexusContext>>();
        // InMemory provider has no connection, so reuse the same named DB
        // that TestBase created. Deterministic name keeps every context
        // in the fan-out pointed at the seeded data.
        var dbName = $"analytics-tests-{Guid.NewGuid():N}";
        factoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
                .UseInMemoryDatabase(dbName)
                .Options;
            return new SailboatNexusContext(opts);
        });

        _sut = new AnalyticsController(
            _mockAlerts.Object,
            _mockTopPerformers.Object,
            _mockInsights.Object,
            _mockForecast.Object,
            _mockStatistics.Object,
            _mockDailyMetrics.Object,
            _mockWatchlist.Object,
            _mockUserKpis.Object,
            _mockDealAnalysis.Object,
            _mockSegmentResolver.Object,
            DbContext,
            factoryMock.Object,
            _mockUserService.Object,
            _mockLogger.Object
        );
    }

    #region GetMarketAlerts Tests

    [Fact]
    public async Task GetMarketAlerts_ReturnsOkWithData()
    {
        var alerts = new List<MarketAlertDto>
        {
            new() { Id = 1, Title = "Price Drop", Description = "Significant price reduction", Type = "alert", Severity = "high", IsActive = true },
            new() { Id = 2, Title = "New Listings", Description = "Surge in new listings", Type = "opportunity", Severity = "medium", IsActive = true }
        };

        _mockAlerts.Setup(x => x.GetMarketAlertsAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        var result = await _sut.GetMarketAlerts(10);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<MarketAlertDto>>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var paged = apiResponse.Data!;
        paged.Items.Should().HaveCount(2, "controller should return all alerts produced by the manager (2 seeded)");
        paged.TotalCount.Should().Be(2, "PagedResult.TotalCount must reflect the manager's full list size");
        paged.Items[0].Title.Should().Be("Price Drop", "first alert title must be preserved in original manager order");
        paged.Items[1].Title.Should().Be("New Listings", "second alert title must be preserved in original manager order");
    }

    [Theory]
    [InlineData(0, 1)]    // Below minimum clamps to 1
    [InlineData(-5, 1)]   // Negative clamps to 1
    [InlineData(100, 50)] // Above maximum clamps to 50
    [InlineData(51, 50)]  // Just above maximum clamps to 50
    public async Task GetMarketAlerts_ClampsLimit(int inputLimit, int expectedLimit)
    {
        _mockAlerts.Setup(x => x.GetMarketAlertsAsync(expectedLimit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MarketAlertDto>());

        await _sut.GetMarketAlerts(inputLimit);

        _mockAlerts.Verify(x => x.GetMarketAlertsAsync(expectedLimit, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetMarketAlerts_Returns500OnException()
    {
        _mockAlerts.Setup(x => x.GetMarketAlertsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database connection failed"));

        var result = await _sut.GetMarketAlerts(10);

        var statusResult = Assert.IsType<ObjectResult>(result.Result);
        statusResult.StatusCode.Should().Be(500, "manager exception must surface as HTTP 500 InternalServerError, not be swallowed or mapped to 200/4xx");
    }

    #endregion

    #region GetTopPerformers Tests

    [Fact]
    public async Task GetTopPerformers_ReturnsOkWithData()
    {
        var performers = new List<TopPerformerDto>
        {
            new() { Rank = 1, Manufacturer = "Beneteau", Volume = 120, AvgPrice = "$95,000", AvgPriceValue = 95000m, Change = "+5.2%", ChangePercent = 5.2m, MarketShare = 15.5m, Trend = "up" },
            new() { Rank = 2, Manufacturer = "Catalina", Volume = 85, AvgPrice = "$72,000", AvgPriceValue = 72000m, Change = "-1.3%", ChangePercent = -1.3m, MarketShare = 10.8m, Trend = "down" }
        };

        _mockTopPerformers.Setup(x => x.GetTopPerformersAsync(5, 30, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(performers);

        var result = await _sut.GetTopPerformers(5, 30, null);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<TopPerformerDto>>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var paged = apiResponse.Data!;
        paged.Items.Should().HaveCount(2, "controller must return every performer the manager supplied (2 seeded)");
        paged.TotalCount.Should().Be(2, "PagedResult.TotalCount must reflect the manager's full list size");
        paged.Items[0].Manufacturer.Should().Be("Beneteau", "highest-ranked performer (Rank=1) must remain at index 0");
        paged.Items[0].Rank.Should().Be(1, "ordering by Rank must be preserved by the controller");
    }

    [Theory]
    [InlineData(0, 5, 1, 7)]     // limit below min clamps to 1, daysBack below min clamps to 7
    [InlineData(25, 400, 20, 365)] // limit above max clamps to 20, daysBack above max clamps to 365
    [InlineData(-1, 3, 1, 7)]    // negative limit clamps to 1, daysBack below 7 clamps to 7
    public async Task GetTopPerformers_ValidatesLimits(int inputLimit, int inputDaysBack, int expectedLimit, int expectedDaysBack)
    {
        _mockTopPerformers.Setup(x => x.GetTopPerformersAsync(expectedLimit, expectedDaysBack, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<TopPerformerDto>());

        await _sut.GetTopPerformers(inputLimit, inputDaysBack, null);

        _mockTopPerformers.Verify(x => x.GetTopPerformersAsync(expectedLimit, expectedDaysBack, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region GetMarketInsights Tests

    [Fact]
    public async Task GetMarketInsights_ReturnsOkWithData()
    {
        var insights = new List<MarketInsightDto>
        {
            new() { Id = 1, Title = "Rising Demand", Insight = "Demand for cruising sailboats is increasing", Confidence = 85, Impact = "High", Category = "demand" },
            new() { Id = 2, Title = "Price Stabilization", Insight = "Prices are stabilizing in the 30-40ft range", Confidence = 72, Impact = "Medium", Category = "pricing" }
        };

        _mockInsights.Setup(x => x.GetMarketInsightsAsync(5, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(insights);

        var result = await _sut.GetMarketInsights(5, null);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<MarketInsightDto>>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var paged = apiResponse.Data!;
        paged.Items.Should().HaveCount(2, "controller should pass through all insights returned by the manager");
        paged.TotalCount.Should().Be(2, "PagedResult.TotalCount must reflect the manager's full list size");
        paged.Items[0].Title.Should().Be("Rising Demand", "first insight title must be preserved in manager-provided order");
        paged.Items[0].Confidence.Should().Be(85, "confidence score must round-trip unchanged through the controller");
    }

    #endregion

    #region GetGrowthForecast Tests

    [Fact]
    public async Task GetGrowthForecast_ReturnsOkWithForecastData()
    {
        var forecast = new GrowthForecastDto
        {
            ProjectedGrowthPercent = 8.5m,
            ConfidenceInterval = 2.3m,
            Trend = "bullish",
            Timeframe = "12 months",
            MonthlyProjections = new List<MonthlyForecastPoint>
            {
                new() { Month = "2026-03", ProjectedValue = 1500m, LowerBound = 1400m, UpperBound = 1600m },
                new() { Month = "2026-04", ProjectedValue = 1550m, LowerBound = 1430m, UpperBound = 1670m }
            },
            KeyDrivers = new List<string> { "Seasonal demand increase", "Low inventory" }
        };

        _mockForecast.Setup(x => x.GetGrowthForecastAsync("12m", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(forecast);

        var result = await _sut.GetGrowthForecast("12m");

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<GrowthForecastDto>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var returnedForecast = apiResponse.Data!;
        returnedForecast.ProjectedGrowthPercent.Should().Be(8.5m, "growth percent must pass through the controller without rounding or truncation");
        returnedForecast.Trend.Should().Be("bullish", "trend label must be relayed verbatim from manager to client");
        returnedForecast.MonthlyProjections.Should().HaveCount(2, "all monthly projection points seeded (2) must be returned");
        returnedForecast.KeyDrivers.Should().HaveCount(2, "all key drivers seeded (2) must be returned");
    }

    #endregion

    #region GetMarketStatistics Tests

    [Fact]
    public async Task GetMarketStatistics_ReturnsOkWithStatistics()
    {
        var statistics = new MarketAnalysisResult
        {
            TotalListings = 5000,
            AveragePrice = 125000m,
            MedianPrice = 95000m,
            MinPrice = 5000m,
            MaxPrice = 2500000m,
            AverageLength = 35.5m,
            TopMakes = new Dictionary<string, int>
            {
                { "Beneteau", 450 },
                { "Catalina", 320 },
                { "Hunter", 280 }
            }
        };

        _mockStatistics.Setup(x => x.GetMarketStatisticsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(statistics);

        var result = await _sut.GetMarketStatistics();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<MarketAnalysisResult>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var returnedStats = apiResponse.Data!;
        returnedStats.TotalListings.Should().Be(5000, "TotalListings must round-trip without aggregation/clamping in controller");
        returnedStats.AveragePrice.Should().Be(125000m, "AveragePrice must preserve full decimal precision");
        returnedStats.MedianPrice.Should().Be(95000m, "MedianPrice must be passed through distinct from AveragePrice");
        returnedStats.TopMakes.Should().HaveCount(3, "all 3 top-make entries seeded (Beneteau/Catalina/Hunter) must be returned");
    }

    #endregion

    #region GetAnalyticsSummary Tests

    [Fact]
    public async Task GetAnalyticsSummary_ReturnsCombinedData()
    {
        // Arrange
        var alerts = new List<MarketAlertDto>
        {
            new() { Id = 1, Title = "Alert 1", IsActive = true }
        };
        var performers = new List<TopPerformerDto>
        {
            new() { Rank = 1, Manufacturer = "Beneteau", Volume = 100 }
        };
        var insights = new List<MarketInsightDto>
        {
            new() { Id = 1, Title = "Insight 1", Confidence = 90 }
        };
        var statistics = new MarketAnalysisResult
        {
            TotalListings = 3000,
            AveragePrice = 100000m
        };
        var forecast = new GrowthForecastDto
        {
            ProjectedGrowthPercent = 5.0m,
            Trend = "stable"
        };

        _mockAlerts.Setup(x => x.GetMarketAlertsAsync(5, It.IsAny<SailboatNexusContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);
        _mockTopPerformers.Setup(x => x.GetTopPerformersAsync(5, 30, null, It.IsAny<SailboatNexusContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(performers);
        _mockInsights.Setup(x => x.GetMarketInsightsAsync(3, null, It.IsAny<SailboatNexusContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(insights);
        _mockStatistics.Setup(x => x.GetMarketStatisticsAsync(It.IsAny<SailboatNexusContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(statistics);
        _mockForecast.Setup(x => x.GetGrowthForecastAsync("6m", null, It.IsAny<SailboatNexusContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(forecast);

        // Act
        var result = await _sut.GetAnalyticsSummary(CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<AnalyticsSummaryDto>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var summary = apiResponse.Data!;
        summary.Alerts.Should().ContainSingle("the alerts sub-collection must contain exactly the one alert seeded into the manager mock");
        summary.TopPerformers.Should().ContainSingle("the top-performers sub-collection must surface the single performer the manager returned");
        summary.Insights.Should().ContainSingle("the insights sub-collection must surface the single insight the manager returned");
        summary.Statistics.Should().NotBeNull("Statistics is a required field in the summary aggregate and must never be left null when the manager returns data");
        summary.Statistics!.TotalListings.Should().Be(3000, "Statistics.TotalListings must be relayed unchanged from the manager mock");
        summary.Forecast.Should().NotBeNull("Forecast is a required field in the summary aggregate and must be populated when GetGrowthForecastAsync returns a value");
        summary.Forecast!.ProjectedGrowthPercent.Should().Be(5.0m, "Forecast.ProjectedGrowthPercent must round-trip exactly through the summary aggregator");
        summary.GeneratedAt.Should().BeOnOrBefore(DateTime.UtcNow, "GeneratedAt timestamp must not be in the future relative to test wall-clock");
        summary.GeneratedAt.Should().BeAfter(DateTime.UtcNow.AddMinutes(-1), "GeneratedAt should be set during the call (within the last minute), not stale");
    }

    #endregion

    #region GetDailyMetrics Tests

    [Fact]
    public async Task GetDailyMetrics_ReturnsOkWithMetricsFromManager()
    {
        var today = DateTime.UtcNow.Date;
        var expected = new List<DailyMetricsDto>
        {
            new() { Date = today.AddDays(-2), TotalListings = 100, NewListings = 5, PriceChanges = 3, AveragePrice = 50000m, AverageLength = 32.0m },
            new() { Date = today.AddDays(-1), TotalListings = 105, NewListings = 8, PriceChanges = 2, AveragePrice = 51000m, AverageLength = 33.5m },
            new() { Date = today, TotalListings = 110, NewListings = 10, PriceChanges = 4, AveragePrice = 52000m, AverageLength = 34.0m }
        };

        _mockDailyMetrics.Setup(x => x.GetDailyMetricsAsync(90, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.GetDailyMetrics(90);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<DailyMetricsDto>>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var paged = apiResponse.Data!;
        paged.Items.Should().HaveCount(3, "controller must return all 3 days of metrics from the manager (today, today-1, today-2)");
        paged.TotalCount.Should().Be(3, "PagedResult.TotalCount must reflect the manager's full list size");
        paged.Items[2].TotalListings.Should().Be(110, "the most recent day (index 2 = today) must have its TotalListings preserved");
        paged.Items[2].NewListings.Should().Be(10, "today's NewListings count must round-trip exactly without summation");
        paged.Items[2].AveragePrice.Should().Be(52000m, "today's AveragePrice must preserve decimal precision through the controller");
    }

    [Theory]
    [InlineData(0, 1)]      // below min clamps to 1
    [InlineData(-10, 1)]    // negative clamps to 1
    [InlineData(500, 365)]  // above max clamps to 365
    [InlineData(400, 365)]  // above max clamps to 365
    public async Task GetDailyMetrics_ClampsDaysBeforeCallingManager(int inputDays, int expectedDays)
    {
        _mockDailyMetrics.Setup(x => x.GetDailyMetricsAsync(expectedDays, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyMetricsDto>());

        var result = await _sut.GetDailyMetrics(inputDays);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        Assert.IsType<ApiResponse<PagedResult<DailyMetricsDto>>>(okResult.Value);
        _mockDailyMetrics.Verify(x => x.GetDailyMetricsAsync(expectedDays, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetDailyMetrics_ReturnsEmptyListWhenNoData()
    {
        _mockDailyMetrics.Setup(x => x.GetDailyMetricsAsync(90, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyMetricsDto>());

        var result = await _sut.GetDailyMetrics(90);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<DailyMetricsDto>>>(okResult.Value);
        apiResponse.Success.Should().BeTrue();
        var paged = apiResponse.Data!;
        Assert.Empty(paged.Items);
        paged.TotalCount.Should().Be(0, "empty manager result should produce TotalCount=0");
    }

    #endregion
}
