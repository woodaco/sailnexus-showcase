using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Constants;
using SailNexus.Controllers.Admin;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Services.SystemMetrics;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Unit tests for AdminAnalyticsController. Exercises every
/// IAdminAnalyticsManager-backed endpoint with a mocked manager, verifies
/// the ApiResponse envelope shape, the null/error/exception branches, and the
/// [Authorize] attribute. The controller is a thin pass-through: it returns
/// Ok(...) on success and StatusCode(...) on failure (no inline parameter
/// validation), so assertions match those exact result types.
/// </summary>
[Trait("Category", "Unit")]
public sealed class AdminAnalyticsControllerTests
{
    private readonly Mock<IAdminAnalyticsManager> _mockManager;
    private readonly AdminAnalyticsController _sut;

    public AdminAnalyticsControllerTests()
    {
        _mockManager = new Mock<IAdminAnalyticsManager>();
        _sut = new AdminAnalyticsController(
            _mockManager.Object,
            Mock.Of<IScraperCrudManager>(),
            Mock.Of<IScraperRunQueryManager>(),
            Mock.Of<Hangfire.IBackgroundJobClient>(),
            Mock.Of<ISystemMetricsProvider>(),
            Mock.Of<ICacheService>(),
            Mock.Of<ILogger<AdminAnalyticsController>>());
    }

    private void SetAdminContext()
    {
        var identity = new ClaimsIdentity(
            [
                new(ClaimTypes.NameIdentifier, "1"),
                new(ClaimTypes.Role, RoleNames.Admin)
            ],
            "Test");
        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
    }

    // ── envelope helpers ───────────────────────────────────────────────

    /// <summary>Assert the result is an Ok(...) carrying a successful envelope, return it.</summary>
    private static ApiResponse<T> UnwrapOk<T>(ActionResult<ApiResponse<T>> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<ApiResponse<T>>(ok.Value);
        Assert.True(envelope.Success);
        return envelope;
    }

    private static T? UnwrapData<T>(ActionResult<ApiResponse<T>> result) => UnwrapOk<T>(result).Data;

    /// <summary>Assert the result is a StatusCode(...) failure envelope with the given code, return it.</summary>
    private static ApiResponse<T> UnwrapStatus<T>(ActionResult<ApiResponse<T>> result, int statusCode)
    {
        var obj = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(statusCode, obj.StatusCode);
        var envelope = Assert.IsType<ApiResponse<T>>(obj.Value);
        Assert.False(envelope.Success);
        return envelope;
    }

    // ── GetOverview ────────────────────────────────────────────────────

    [Fact]
    public async Task GetOverview_ReturnsSuccessEnvelope()
    {
        var overview = new AdminAnalyticsOverview
        {
            TotalScrapers = 12,
            ActiveScrapers = 10,
            TotalRuns = 5000,
            SuccessfulRuns = 4850,
            SuccessRate = 0.97,
            TotalItemsToday = 1200,
            ItemsThisWeek = 8400,
            RecentErrors = 150,
            TotalListings = 1234,
            NewListingsToday = 45,
            SystemHealth = "Healthy",
            Uptime = 99.9,
            DataQualityScore = 0.89,
            TotalItemsProcessed = 50000,
            AvgResponseTimeSeconds = 0.25,
            RunningScrapers = 3,
            ItemsYesterday = 1100,
            SuccessRateLastWeek = 0.96,
            AlertsLastHour = 2
        };
        _mockManager.Setup(m => m.GetOverviewAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(overview);
        SetAdminContext();

        var result = await _sut.GetOverview();

        var data = UnwrapData<AdminAnalyticsOverview>(result);
        Assert.NotNull(data);
        Assert.Equal(1234, data.TotalListings);
        Assert.Equal("Healthy", data.SystemHealth);
        Assert.Equal(0.97, data.SuccessRate);
    }

    [Fact]
    public async Task GetOverview_Returns500WhenOverviewIsNull()
    {
        _mockManager.Setup(m => m.GetOverviewAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((AdminAnalyticsOverview?)null);
        SetAdminContext();

        var result = await _sut.GetOverview();

        var envelope = UnwrapStatus<AdminAnalyticsOverview>(result, 500);
        Assert.Null(envelope.Data);
        Assert.Equal("OVERVIEW_NULL", envelope.Error!.Code);
    }

    [Fact]
    public async Task GetOverview_Returns503WhenManagerThrowsInvalidOperationException()
    {
        _mockManager.Setup(m => m.GetOverviewAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));
        SetAdminContext();

        var result = await _sut.GetOverview();

        UnwrapStatus<AdminAnalyticsOverview>(result, 503);
    }

    [Fact]
    public async Task GetOverview_Returns500WhenManagerThrows()
    {
        _mockManager.Setup(m => m.GetOverviewAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("boom"));
        SetAdminContext();

        var result = await _sut.GetOverview();

        UnwrapStatus<AdminAnalyticsOverview>(result, 500);
    }

    // ── GetScraperStatistics ───────────────────────────────────────────

    [Fact]
    public async Task GetScraperStatistics_ReturnsList()
    {
        var stats = new List<ScraperAnalyticsDto>
        {
            new()
            {
                ScraperConfigurationId = 1,
                ScraperName = "test-scraper",
                Status = "Running",
                ResponseTime = 150,
                Throughput = 500,
                ErrorRate = 0.02,
                TotalRuns = 100,
                SuccessfulRuns = 98,
                FailedRuns = 2,
                TotalItemsScraped = 50000,
                LastRun = DateTime.UtcNow.AddHours(-1),
                NextRun = DateTime.UtcNow.AddHours(23)
            }
        };
        _mockManager.Setup(m => m.GetScraperStatisticsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(stats);
        SetAdminContext();

        var result = await _sut.GetScraperStatistics();

        var data = UnwrapData<List<ScraperAnalyticsDto>>(result);
        Assert.NotNull(data);
        Assert.Single(data);
        Assert.Equal("test-scraper", data[0].ScraperName);
        Assert.Equal(50000, data[0].TotalItemsScraped);
    }

    [Fact]
    public async Task GetScraperStatistics_ReturnsEmptyListWhenNull()
    {
        _mockManager.Setup(m => m.GetScraperStatisticsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((List<ScraperAnalyticsDto>?)null);
        SetAdminContext();

        var result = await _sut.GetScraperStatistics();

        var data = UnwrapData<List<ScraperAnalyticsDto>>(result);
        Assert.NotNull(data);
        Assert.Empty(data);
    }

    // ── GetDataQuality ─────────────────────────────────────────────────

    [Fact]
    public async Task GetDataQuality_ReturnsSuccessEnvelope()
    {
        var dq = new DataQualityAnalyticsDto
        {
            TotalRecords = 10000,
            ValidRecords = 8500,
            IncompleteRecords = 1200,
            DuplicateRecords = 300,
            OverallScore = 0.85,
            DataCompleteness = 0.88,
            DataAccuracy = 0.91,
            DataConsistency = 0.82,
            Issues = new List<DataQualityIssueSummary>
            {
                new()
                {
                    Type = "MissingField",
                    Count = 12,
                    Severity = "High",
                    Description = "Hull length missing"
                }
            }
        };
        _mockManager.Setup(m => m.GetDataQualityAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dq);
        SetAdminContext();

        var result = await _sut.GetDataQuality();

        var data = UnwrapData<DataQualityAnalyticsDto>(result);
        Assert.NotNull(data);
        Assert.Equal(0.85, data.OverallScore);
        Assert.Single(data.Issues);
        Assert.Equal("MissingField", data.Issues[0].Type);
    }

    [Fact]
    public async Task GetDataQuality_Returns500WhenNull()
    {
        _mockManager.Setup(m => m.GetDataQualityAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((DataQualityAnalyticsDto?)null);
        SetAdminContext();

        var result = await _sut.GetDataQuality();

        var envelope = UnwrapStatus<DataQualityAnalyticsDto>(result, 500);
        Assert.Null(envelope.Data);
    }

    // ── GetPerformanceMetrics ──────────────────────────────────────────

    [Fact]
    public async Task GetPerformanceMetrics_ReturnsSuccessEnvelope()
    {
        var metrics = new PerformanceMetrics
        {
            Period = "7d",
            AverageRunSeconds = 45.5,
            P95RunSeconds = 120.0,
            P99RunSeconds = 180.0,
            Throughput = 1000,
            ErrorRate = 0.03,
            RunsPerDay = 24.5,
            SystemLoad = 45.0,
            MemoryUsage = 62.0,
            DiskUsage = 71.0,
            UptimeSeconds = 864000,
            ScraperPerformance = new List<ScraperPerformance>
            {
                new()
                {
                    ScraperConfigurationId = 1,
                    Name = "s1",
                    ResponseTime = 150,
                    Throughput = 500,
                    ErrorRate = 0.02,
                    Status = "Running"
                }
            }
        };
        _mockManager.Setup(m => m.GetPerformanceMetricsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(metrics);
        SetAdminContext();

        var result = await _sut.GetPerformanceMetrics();

        var data = UnwrapData<PerformanceMetrics>(result);
        Assert.NotNull(data);
        Assert.Equal("7d", data.Period);
        Assert.Equal(1000, data.Throughput);
        Assert.Single(data.ScraperPerformance);
    }

    [Fact]
    public async Task GetPerformanceMetrics_Returns500WhenNull()
    {
        _mockManager.Setup(m => m.GetPerformanceMetricsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((PerformanceMetrics?)null);
        SetAdminContext();

        var result = await _sut.GetPerformanceMetrics();

        var envelope = UnwrapStatus<PerformanceMetrics>(result, 500);
        Assert.Null(envelope.Data);
    }

    // ── GetScraperPerformance ──────────────────────────────────────────

    [Fact]
    public async Task GetScraperPerformance_ReturnsSuccessEnvelope()
    {
        var perf = new ScraperPerformanceData
        {
            HourlyMetrics = new List<HourlyMetric>
            {
                new()
                {
                    Hour = 14,
                    ItemsScraped = 50,
                    SuccessRate = 98.0,
                    AvgResponseTime = 0.15,
                    ErrorRate = 2.0,
                    RunCount = 10
                }
            },
            DailyMetrics = new List<DailyMetric>
            {
                new()
                {
                    Date = DateTime.UtcNow.Date.AddDays(-1),
                    ItemsScraped = 200,
                    AvgResponseTime = 0.18,
                    SuccessRate = 96.0,
                    RunCount = 40
                }
            },
            Summary = new PerformanceSummary
            {
                TotalRuns = 100,
                SuccessfulRuns = 96,
                TotalItems = 2000,
                AvgItemsPerRun = 20.0,
                PeakItems = 50,
                AvgResponseTime = 0.17
            }
        };
        _mockManager.Setup(m => m.GetScraperPerformanceAsync(1, 24, It.IsAny<CancellationToken>()))
            .ReturnsAsync(perf);
        SetAdminContext();

        var result = await _sut.GetScraperPerformance(1, 24);

        var data = UnwrapData<ScraperPerformanceData>(result);
        Assert.NotNull(data);
        Assert.Equal(2000, data.Summary.TotalItems);
        Assert.Single(data.HourlyMetrics);
        Assert.Single(data.DailyMetrics);
    }

    [Fact]
    public async Task GetScraperPerformance_Returns500WhenManagerReturnsNull()
    {
        _mockManager.Setup(m => m.GetScraperPerformanceAsync(1, 24, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperPerformanceData?)null);
        SetAdminContext();

        // Controller dereferences result.Summary in the success message; a
        // null payload throws and is caught -> 500.
        var result = await _sut.GetScraperPerformance(1, 24);

        UnwrapStatus<ScraperPerformanceData>(result, 500);
    }

    [Fact]
    public async Task GetScraperPerformance_Returns500WhenManagerThrows()
    {
        _mockManager.Setup(m => m.GetScraperPerformanceAsync(1, 24, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("boom"));
        SetAdminContext();

        var result = await _sut.GetScraperPerformance(1, 24);

        UnwrapStatus<ScraperPerformanceData>(result, 500);
    }

    // ── GetVolumeStats ─────────────────────────────────────────────────

    [Fact]
    public async Task GetVolumeStats_ReturnsSuccessEnvelope()
    {
        var stats = new VolumeStatsDto
        {
            Labels = new List<string> { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" },
            Datasets = new List<VolumeDatasetDto>
            {
                new()
                {
                    Label = "Items Processed",
                    Data = new List<int> { 7000, 7200, 6800, 7100, 7300, 5000, 4000 },
                    BackgroundColor = "rgba(147, 51, 234, 0.8)"
                }
            }
        };
        _mockManager.Setup(m => m.GetVolumeStatsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(stats);
        SetAdminContext();

        var result = await _sut.GetVolumeStats();

        var data = UnwrapData<VolumeStatsDto>(result);
        Assert.NotNull(data);
        Assert.Equal(7, data.Labels.Count);
        Assert.Single(data.Datasets);
        Assert.Equal("Items Processed", data.Datasets[0].Label);
        Assert.Equal(7, data.Datasets[0].Data.Count);
    }

    [Fact]
    public async Task GetVolumeStats_ReturnsOkWithNullDataWhenManagerReturnsNull()
    {
        _mockManager.Setup(m => m.GetVolumeStatsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((VolumeStatsDto?)null);
        SetAdminContext();

        // No null-guard here: a null payload is wrapped in a successful
        // envelope with null Data.
        var result = await _sut.GetVolumeStats();

        var envelope = UnwrapOk<VolumeStatsDto>(result);
        Assert.Null(envelope.Data);
    }

    // ── GetAllScraperRuns ──────────────────────────────────────────────

    [Fact]
    public async Task GetAllScraperRuns_ReturnsPagedResult()
    {
        var paged = new PagedResult<ScraperRunSummaryDto>
        {
            Items = new List<ScraperRunSummaryDto>
            {
                new()
                {
                    Id = 1,
                    ScraperConfigurationId = 1,
                    ScraperName = "test-scraper",
                    Status = "Completed",
                    StartTime = DateTime.UtcNow.AddHours(-1),
                    EndTime = DateTime.UtcNow,
                    DurationMinutes = 60,
                    ItemsProcessed = 100,
                    ItemsFound = 120,
                    ItemsAdded = 95,
                    ItemsUpdated = 5,
                    ItemsErrored = 20
                }
            },
            TotalCount = 1,
            Page = 1,
            PageSize = 10,
            TotalPages = 1
        };
        _mockManager.Setup(m => m.GetAllScraperRunsAsync(7, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(paged);
        SetAdminContext();

        var result = await _sut.GetAllScraperRuns(7, 1, 10);

        var data = UnwrapData<PagedResult<ScraperRunSummaryDto>>(result);
        Assert.NotNull(data);
        Assert.Single(data.Items);
        Assert.Equal(1, data.TotalCount);
        Assert.Equal(1, data.Page);
        Assert.Equal(10, data.PageSize);
        Assert.Equal("Completed", data.Items[0].Status);
        Assert.Equal(100, data.Items[0].ItemsProcessed);
    }

    [Fact]
    public async Task GetAllScraperRuns_Returns500WhenManagerReturnsNull()
    {
        _mockManager.Setup(m => m.GetAllScraperRunsAsync(7, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PagedResult<ScraperRunSummaryDto>?)null);
        SetAdminContext();

        // Controller dereferences paged.Items in the success message; a null
        // payload throws and is caught -> 500.
        var result = await _sut.GetAllScraperRuns(7, 1, 10);

        UnwrapStatus<PagedResult<ScraperRunSummaryDto>>(result, 500);
    }

    [Fact]
    public async Task GetAllScraperRuns_ClampsPageSizeTo1000()
    {
        var paged = new PagedResult<ScraperRunSummaryDto>
        {
            Items = new List<ScraperRunSummaryDto>(),
            TotalCount = 0,
            Page = 1,
            PageSize = 1000,
            TotalPages = 0
        };
        _mockManager.Setup(m => m.GetAllScraperRunsAsync(7, 1, 1000, It.IsAny<CancellationToken>()))
            .ReturnsAsync(paged);
        SetAdminContext();

        var result = await _sut.GetAllScraperRuns(7, 1, 5000);

        var data = UnwrapData<PagedResult<ScraperRunSummaryDto>>(result);
        Assert.NotNull(data);
        _mockManager.Verify(
            m => m.GetAllScraperRunsAsync(7, 1, 1000, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetAllScraperRuns_ClampsPageAndPageSizeToLowerBound()
    {
        var paged = new PagedResult<ScraperRunSummaryDto>
        {
            Items = new List<ScraperRunSummaryDto>(),
            TotalCount = 0,
            Page = 1,
            PageSize = 1,
            TotalPages = 0
        };
        _mockManager.Setup(m => m.GetAllScraperRunsAsync(7, 1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(paged);
        SetAdminContext();

        var result = await _sut.GetAllScraperRuns(7, -3, 0);

        var data = UnwrapData<PagedResult<ScraperRunSummaryDto>>(result);
        Assert.NotNull(data);
        _mockManager.Verify(
            m => m.GetAllScraperRunsAsync(7, 1, 1, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── Authorization (attribute, not enforced on a direct unit call) ──

    [Fact]
    public void Controller_IsAuthorizedForAdminOrSuperAdmin()
    {
        var attr = typeof(AdminAnalyticsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal(RoleNames.AdminOrSuperAdmin, attr!.Roles);
    }
}
