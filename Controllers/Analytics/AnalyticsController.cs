using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Filters;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services;

namespace SailNexus.Controllers.Analytics;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[AnalyticsMetrics]
public class AnalyticsController : ControllerBase
{
    // T-0688 Wave C: depend on the eight narrow analytics interfaces this
    // controller actually uses instead of the old 14-method god IAnalyticsManager.
    private readonly IMarketAlertsManager _marketAlerts;
    private readonly ITopPerformersManager _topPerformers;
    private readonly IMarketInsightsManager _marketInsights;
    private readonly IGrowthForecastManager _growthForecast;
    private readonly IMarketStatisticsManager _marketStatistics;
    private readonly IDailyMetricsManager _dailyMetrics;
    private readonly IWatchlistMoversManager _watchlistMovers;
    private readonly IUserKpisManager _userKpis;
    private readonly IBoatListingDealAnalysisManager _dealAnalysis;
    private readonly ISegmentFilterResolver _segmentResolver;
    private readonly SailboatNexusContext _dbContext;
    private readonly IDbContextFactory<SailboatNexusContext> _dbContextFactory;
    private readonly IUserService _userService;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(
        IMarketAlertsManager marketAlerts,
        ITopPerformersManager topPerformers,
        IMarketInsightsManager marketInsights,
        IGrowthForecastManager growthForecast,
        IMarketStatisticsManager marketStatistics,
        IDailyMetricsManager dailyMetrics,
        IWatchlistMoversManager watchlistMovers,
        IUserKpisManager userKpis,
        IBoatListingDealAnalysisManager dealAnalysis,
        ISegmentFilterResolver segmentResolver,
        SailboatNexusContext dbContext,
        IDbContextFactory<SailboatNexusContext> dbContextFactory,
        IUserService userService,
        ILogger<AnalyticsController> logger)
    {
        _marketAlerts = marketAlerts ?? throw new ArgumentNullException(nameof(marketAlerts));
        _topPerformers = topPerformers ?? throw new ArgumentNullException(nameof(topPerformers));
        _marketInsights = marketInsights ?? throw new ArgumentNullException(nameof(marketInsights));
        _growthForecast = growthForecast ?? throw new ArgumentNullException(nameof(growthForecast));
        _marketStatistics = marketStatistics ?? throw new ArgumentNullException(nameof(marketStatistics));
        _dailyMetrics = dailyMetrics ?? throw new ArgumentNullException(nameof(dailyMetrics));
        _watchlistMovers = watchlistMovers ?? throw new ArgumentNullException(nameof(watchlistMovers));
        _userKpis = userKpis ?? throw new ArgumentNullException(nameof(userKpis));
        _dealAnalysis = dealAnalysis ?? throw new ArgumentNullException(nameof(dealAnalysis));
        _segmentResolver = segmentResolver ?? throw new ArgumentNullException(nameof(segmentResolver));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("alerts")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<MarketAlertDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketAlertDto>>>> GetMarketAlerts(
        [FromQuery] int limit = 10,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            // W7-13: clamp the paging args BEFORE we hand them to ToPagedResult so
            // Skip/Take operate on the validated bounds — not the raw query string.
            limit = Math.Clamp(limit, 1, 50);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            _logger.LogInformation("Fetching market alerts with limit {Limit}", limit);

            var alerts = await _marketAlerts.GetMarketAlertsAsync(limit);

            _logger.LogInformation("Successfully retrieved {Count} market alerts", alerts.Count);
            return Ok(ApiResponse<PagedResult<MarketAlertDto>>.Ok(alerts.ToPagedResult(page, pageSize)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for market alerts request");
            return BadRequest(ApiResponse<PagedResult<MarketAlertDto>>.ValidationError("Invalid request parameters"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for GetMarketAlerts");
            return StatusCode(500, ApiResponse<PagedResult<MarketAlertDto>>.InternalError("Analytics service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting market alerts");
            return StatusCode(500, ApiResponse<PagedResult<MarketAlertDto>>.InternalError("An error occurred while loading market alerts."));
        }
    }

    /// <summary>
    /// Resolves an optional savedSearchId query parameter into a typed
    /// <see cref="SegmentFilter"/> for the authenticated user. Returns null
    /// when no id is provided or the id doesn't belong to the user.
    /// </summary>
    private async Task<SegmentFilter?> ResolveSegmentAsync(int? savedSearchId)
    {
        if (!savedSearchId.HasValue || savedSearchId.Value <= 0) return null;

        var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId)) return null;

        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            return await _segmentResolver.LoadSegmentFilterAsync(userId, savedSearchId.Value);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve segment filter for savedSearchId {Id}", savedSearchId);
            return null;
        }
    }

    /// <summary>
    /// Favorited listings whose price changed within the lookback window.
    /// Powers the Pulse tab "Watchlist movers" table.
    /// </summary>
    [HttpGet("watchlist-movers")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<WatchlistMoverDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<WatchlistMoverDto>>>> GetWatchlistMovers(
        [FromQuery] int days = 30,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId)) return Unauthorized(ApiResponse<PagedResult<WatchlistMoverDto>>.Unauthorized());

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var movers = await _watchlistMovers.GetWatchlistMoversAsync(userId, days);
            return Ok(ApiResponse<PagedResult<WatchlistMoverDto>>.Ok(movers.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching watchlist movers");
            return StatusCode(500, ApiResponse<PagedResult<WatchlistMoverDto>>.InternalError("Failed to load watchlist movers."));
        }
    }

    /// <summary>
    /// Single payload for the persistent KPI band: watchlist value,
    /// best deal, alerts this week, and market direction. One round trip
    /// instead of four parallel calls.
    /// </summary>
    [HttpGet("user-kpis")]
    [ProducesResponseType(typeof(UserKpisDto), 200)]
    public async Task<ActionResult<ApiResponse<UserKpisDto>>> GetUserKpis()
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId)) return Unauthorized(ApiResponse<UserKpisDto>.Unauthorized());

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var kpis = await _userKpis.GetUserKpisAsync(userId);
            return Ok(ApiResponse<UserKpisDto>.Ok(kpis));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching user KPIs");
            return StatusCode(500, ApiResponse<UserKpisDto>.InternalError("Failed to load KPIs."));
        }
    }

    [HttpGet("top-performers")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TopPerformerDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<TopPerformerDto>>>> GetTopPerformers(
        [FromQuery] int limit = 5,
        [FromQuery] int daysBack = 30,
        [FromQuery] int? savedSearchId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            // Validate input
            if (limit < 1) limit = 1;
            if (limit > 20) limit = 20;
            if (daysBack < 7) daysBack = 7;
            if (daysBack > 365) daysBack = 365;

            var segment = await ResolveSegmentAsync(savedSearchId);
            _logger.LogInformation("Fetching top performers with limit {Limit}, daysBack {DaysBack}, segment {Segment}", limit, daysBack, segment?.SavedSearchId);

            var performers = await _topPerformers.GetTopPerformersAsync(limit, daysBack, segment);

            _logger.LogInformation("Successfully retrieved {Count} top performers", performers.Count);
            return Ok(ApiResponse<PagedResult<TopPerformerDto>>.Ok(performers.ToPagedResult(page, pageSize)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for top performers request");
            return BadRequest(ApiResponse<PagedResult<TopPerformerDto>>.ValidationError("Invalid request parameters"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for GetTopPerformers");
            return StatusCode(500, ApiResponse<PagedResult<TopPerformerDto>>.InternalError("Analytics service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting top performers");
            return StatusCode(500, ApiResponse<PagedResult<TopPerformerDto>>.InternalError("An error occurred while loading top performers."));
        }
    }

    [HttpGet("insights")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<MarketInsightDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketInsightDto>>>> GetMarketInsights(
        [FromQuery] int limit = 5,
        [FromQuery] int? savedSearchId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            // Validate input
            if (limit < 1) limit = 1;
            if (limit > 20) limit = 20;

            var segment = await ResolveSegmentAsync(savedSearchId);
            _logger.LogInformation("Fetching market insights with limit {Limit}, segment {Segment}", limit, segment?.SavedSearchId);

            var insights = await _marketInsights.GetMarketInsightsAsync(limit, segment);

            _logger.LogInformation("Successfully retrieved {Count} market insights", insights.Count);
            return Ok(ApiResponse<PagedResult<MarketInsightDto>>.Ok(insights.ToPagedResult(page, pageSize)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for market insights request");
            return BadRequest(ApiResponse<PagedResult<MarketInsightDto>>.ValidationError("Invalid request parameters"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for GetMarketInsights");
            return StatusCode(500, ApiResponse<PagedResult<MarketInsightDto>>.InternalError("Analytics service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting market insights");
            return StatusCode(500, ApiResponse<PagedResult<MarketInsightDto>>.InternalError("An error occurred while loading market insights."));
        }
    }

    [HttpGet("growth-forecast")]
    [ProducesResponseType(typeof(GrowthForecastDto), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<GrowthForecastDto>>> GetGrowthForecast(
        [FromQuery] string timeframe = "12m",
        [FromQuery] int? savedSearchId = null)
    {
        try
        {
            var segment = await ResolveSegmentAsync(savedSearchId);
            _logger.LogInformation("Fetching growth forecast for timeframe {Timeframe}, segment {Segment}", timeframe, segment?.SavedSearchId);

            var forecast = await _growthForecast.GetGrowthForecastAsync(timeframe, segment);

            _logger.LogInformation("Successfully generated growth forecast: {GrowthPercent}%", forecast.ProjectedGrowthPercent);
            return Ok(ApiResponse<GrowthForecastDto>.Ok(forecast));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for growth forecast request");
            return BadRequest(ApiResponse<GrowthForecastDto>.ValidationError("Invalid request parameters"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for GetGrowthForecast");
            return StatusCode(500, ApiResponse<GrowthForecastDto>.InternalError("Analytics service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting growth forecast");
            return StatusCode(500, ApiResponse<GrowthForecastDto>.InternalError("An error occurred while calculating growth forecast."));
        }
    }

    [HttpGet("statistics")]
    [ProducesResponseType(typeof(MarketAnalysisResult), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<MarketAnalysisResult>>> GetMarketStatistics()
    {
        try
        {
            _logger.LogInformation("Fetching market statistics");

            var statistics = await _marketStatistics.GetMarketStatisticsAsync();

            _logger.LogInformation("Successfully retrieved market statistics for {Count} listings", statistics.TotalListings);
            return Ok(ApiResponse<MarketAnalysisResult>.Ok(statistics));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for market statistics request");
            return BadRequest(ApiResponse<MarketAnalysisResult>.ValidationError("Invalid request parameters"));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for GetMarketStatistics");
            return StatusCode(500, ApiResponse<MarketAnalysisResult>.InternalError("Analytics service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting market statistics");
            return StatusCode(500, ApiResponse<MarketAnalysisResult>.InternalError("An error occurred while loading market statistics."));
        }
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(AnalyticsSummaryDto), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<AnalyticsSummaryDto>>> GetAnalyticsSummary(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Fetching analytics summary");

            // Fan out: each task owns its own SailboatNexusContext via
            // IDbContextFactory so the five manager calls run truly in parallel.
            async Task<T> WithContextAsync<T>(Func<SailboatNexusContext, CancellationToken, Task<T>> body)
            {
                await using var ctx = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
                return await body(ctx, cancellationToken);
            }

            var alertsTask = WithContextAsync((ctx, ct) => _marketAlerts.GetMarketAlertsAsync(5, ctx, ct));
            var performersTask = WithContextAsync((ctx, ct) => _topPerformers.GetTopPerformersAsync(5, 30, null, ctx, ct));
            var insightsTask = WithContextAsync((ctx, ct) => _marketInsights.GetMarketInsightsAsync(3, null, ctx, ct));
            var statisticsTask = WithContextAsync((ctx, ct) => _marketStatistics.GetMarketStatisticsAsync(ctx, ct));
            var forecastTask = WithContextAsync((ctx, ct) => _growthForecast.GetGrowthForecastAsync("6m", null, ctx, ct));

            await Task.WhenAll(alertsTask, performersTask, insightsTask, statisticsTask, forecastTask);

            var summary = new AnalyticsSummaryDto
            {
                Alerts = alertsTask.Result,
                TopPerformers = performersTask.Result,
                Insights = insightsTask.Result,
                Statistics = statisticsTask.Result,
                Forecast = forecastTask.Result,
                GeneratedAt = DateTime.UtcNow
            };

            _logger.LogInformation("Successfully generated analytics summary");
            return Ok(ApiResponse<AnalyticsSummaryDto>.Ok(summary));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting analytics summary");
            return StatusCode(500, ApiResponse<AnalyticsSummaryDto>.InternalError("An error occurred while loading analytics summary."));
        }
    }

    /// <summary>
    /// W7-1: canonical analytics-deals endpoint powering the Deals tab's
    /// "Top opportunities" rail. Returns top-N listings by persisted
    /// <c>DealScore</c> with a 30-day price-drop percent computed inline.
    /// </summary>
    [HttpGet("deals")]
    [ProducesResponseType(typeof(ApiResponse<DealsResponseDto>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<DealsResponseDto>>> GetAnalyticsDeals(
        [FromQuery] int limit = 20,
        [FromQuery] int? savedSearchId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 100);

            // Segment scoping mirrors the rest of /api/analytics/*. When the user
            // owns the saved-search id, filter the top-deals down to listings
            // matching the segment; otherwise pull the global top-N.
            var segment = await ResolveSegmentAsync(savedSearchId);

            var topDeals = await _dealAnalysis.GetTopDealsAsync(limit, minScore: null, cancellationToken);

            // Apply segment filter in-memory — the top-N is already bounded so
            // this is cheap and avoids leaking segment filtering into the
            // dealAnalysis interface.
            if (segment != null)
            {
                topDeals = topDeals.Where(d =>
                    (string.IsNullOrEmpty(segment.Make) || string.Equals(d.Make, segment.Make, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(segment.Model) || string.Equals(d.Model, segment.Model, StringComparison.OrdinalIgnoreCase)) &&
                    (!segment.MinPrice.HasValue || d.Price >= segment.MinPrice.Value) &&
                    (!segment.MaxPrice.HasValue || d.Price <= segment.MaxPrice.Value) &&
                    (!segment.MinLength.HasValue || (d.LengthOverall ?? 0m) >= segment.MinLength.Value) &&
                    (!segment.MaxLength.HasValue || (d.LengthOverall ?? 0m) <= segment.MaxLength.Value))
                    .ToList();
            }

            // Compute 30-day price-drop% from PriceHistories in one round trip.
            var listingIds = topDeals.Select(d => d.BoatListingId).ToList();
            var dropCutoff = DateTime.UtcNow.AddDays(-30);

            // Use min(price) within window vs latest price to capture the
            // largest drop the listing saw — matches the SPA's expectation of
            // "biggest recent reduction".
            var historiesByListing = listingIds.Count == 0
                ? new Dictionary<int, (decimal Latest, decimal? Prior)>()
                : await _dbContext.PriceHistories
                    .AsNoTracking()
                    .Where(ph => listingIds.Contains(ph.BoatListingId) && ph.RecordedDate >= dropCutoff)
                    .GroupBy(ph => ph.BoatListingId)
                    .Select(g => new
                    {
                        Id = g.Key,
                        Latest = g.OrderByDescending(ph => ph.RecordedDate).First().Price,
                        Prior = (decimal?)g.Max(ph => ph.Price),
                    })
                    .ToDictionaryAsync(x => x.Id, x => (x.Latest, x.Prior), cancellationToken);

            var deals = topDeals
                .Select(d =>
                {
                    decimal? dropPct = null;
                    if (historiesByListing.TryGetValue(d.BoatListingId, out var hist)
                        && hist.Prior.HasValue && hist.Prior.Value > 0m)
                    {
                        var pct = (hist.Latest - hist.Prior.Value) / hist.Prior.Value * 100m;
                        // Only surface meaningful changes (>= 0.5% magnitude).
                        if (Math.Abs(pct) >= 0.5m)
                        {
                            dropPct = Math.Round(pct, 2);
                        }
                    }

                    return new DealSummaryDto
                    {
                        ListingId = d.BoatListingId,
                        Title = d.Title,
                        DealScore = d.DealScore,
                        PriceDropPercent = dropPct,
                    };
                })
                .ToList();

            var response = new DealsResponseDto
            {
                Deals = deals,
                LastUpdated = DateTime.UtcNow.ToString("O"),
            };

            return Ok(ApiResponse<DealsResponseDto>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting analytics deals");
            return StatusCode(500, ApiResponse<DealsResponseDto>.InternalError("An error occurred while loading analytics deals."));
        }
    }

    [HttpGet("daily-metrics")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DailyMetricsDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<DailyMetricsDto>>>> GetDailyMetrics(
        [FromQuery] int days = 90,
        [FromQuery] int? savedSearchId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 90)
    {
        try
        {
            days = Math.Clamp(days, 1, 365);
            var segment = await ResolveSegmentAsync(savedSearchId);
            _logger.LogInformation("Fetching daily metrics for past {Days} days, segment {Segment}", days, segment?.SavedSearchId);

            var metrics = await _dailyMetrics.GetDailyMetricsAsync(days, segment);

            _logger.LogInformation("Retrieved {Count} daily metrics rows", metrics.Count);
            return Ok(ApiResponse<PagedResult<DailyMetricsDto>>.Ok(metrics.ToPagedResult(page, pageSize, maxPageSize: 365)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting daily metrics");
            return StatusCode(500, ApiResponse<PagedResult<DailyMetricsDto>>.InternalError("An error occurred while loading daily metrics."));
        }
    }
}

public class AnalyticsSummaryDto
{
    public List<MarketAlertDto> Alerts { get; set; } = new();
    public List<TopPerformerDto> TopPerformers { get; set; } = new();
    public List<MarketInsightDto> Insights { get; set; } = new();
    public MarketAnalysisResult? Statistics { get; set; }
    public GrowthForecastDto? Forecast { get; set; }
    public DateTime GeneratedAt { get; set; }
}
