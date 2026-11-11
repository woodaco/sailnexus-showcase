using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Semantic;

/// <summary>
/// Analytics &amp; reporting surface — dashboard hydration, insights reports,
/// trend analysis, performance metrics, recent analyses, and top clusters.
/// URLs preserved byte-for-byte under <c>/api/semanticintelligence</c>.
///
/// Pure pull surface — no SignalR broadcasts. Real-time semantic events
/// are emitted by the `scraper:semantic` stream consumer via
/// <see cref="ISemanticBroadcaster"/>.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize]
public class SemanticIntelligenceAnalyticsController : ApiControllerBase
{
    private readonly IPythonSemanticHealthManager _health;
    private readonly ISemanticInsightsManager _insights;
    private readonly IMarketIntelligenceManager _marketIntelligence;
    private readonly ILogger<SemanticIntelligenceAnalyticsController> _logger;

    public SemanticIntelligenceAnalyticsController(
        IPythonSemanticHealthManager health,
        ISemanticInsightsManager insights,
        IMarketIntelligenceManager marketIntelligence,
        ILogger<SemanticIntelligenceAnalyticsController> logger)
    {
        _health = health;
        _insights = insights;
        _marketIntelligence = marketIntelligence;
        _logger = logger;
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("dashboard")]
    public async Task<ActionResult<ApiResponse<SemanticIntelligenceDashboardDto>>> GenerateSemanticIntelligenceDashboard(
        [FromBody] SemanticIntelligenceDashboardRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Generating semantic intelligence dashboard");

            var dashboard = new SemanticIntelligenceDashboardDto
            {
                GeneratedAt = DateTime.UtcNow
            };

            // Get system overview
            var systemHealth = await _health.GetSystemHealthAsync(cancellationToken);
            dashboard.SystemOverview = new SemanticIntelligenceSystemDto
            {
                IsAvailable = systemHealth.IsHealthy,
                SystemHealth = systemHealth.OverallStatus,
                LastUpdate = systemHealth.LastHealthCheck
            };

            // Get performance metrics
            if (request.IncludeDetailedMetrics)
            {
                dashboard.PerformanceMetrics = await _insights.GetSemanticPerformanceMetricsAsync(
                    request.FromDate, request.ToDate, cancellationToken);
            }

            // Get recent analyses (default limit or from request)
            if (request.IncludeRecentAnalyses)
            {
                var limit = request.MaxRecentItems;
                dashboard.RecentAnalyses = await _insights.GetRecentAnalysesAsync(limit, cancellationToken);
            }

            // Get top clusters
            dashboard.TopClusters = await _insights.GetTopClustersAsync(request.MaxRecentItems, cancellationToken);

            // Get market insights
            if (request.IncludeMarketInsights)
            {
                dashboard.MarketInsights = await _marketIntelligence.GetMarketInsightsSummaryAsync(cancellationToken);
            }

            // Get learning statistics
            if (request.IncludeLearningStatistics)
            {
                var learningStats = await _marketIntelligence.GetLearningSystemStatisticsAsync(request.FromDate, request.ToDate, cancellationToken);
                dashboard.LearningStatistics = learningStats;
            }

            // Get recommendation statistics
            dashboard.RecommendationStats = await _insights.GetRecommendationStatisticsAsync(request.FromDate, request.ToDate, cancellationToken);

            // Get top market segments
            dashboard.TopMarketSegments = await _insights.GetAllMarketSegmentsAsync(null, request.MaxRecentItems, cancellationToken);

            // Get system alerts
            dashboard.SystemAlerts = await _marketIntelligence.GetSystemAlertsAsync(cancellationToken);

            return Ok(ApiResponse<SemanticIntelligenceDashboardDto>.Ok(dashboard));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating semantic intelligence dashboard");
            return StatusCode(500, ApiResponse<SemanticIntelligenceDashboardDto>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Generate semantic insights report.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("analytics/insights-report")]
    public async Task<ActionResult<ApiResponse<SemanticInsightsReport>>> GenerateSemanticInsightsReport(
        [FromBody] SemanticInsightsReportRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _insights.GenerateSemanticInsightsReportAsync(
                request.FromDate,
                request.ToDate,
                request.ScraperIds,
                cancellationToken
            );

            return Ok(ApiResponse<SemanticInsightsReport>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating semantic insights report");
            return StatusCode(500, ApiResponse<SemanticInsightsReport>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get semantic trends analysis.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("analytics/trends")]
    public async Task<ActionResult<ApiResponse<PagedResult<SemanticTrendAnalysisDto>>>> GetSemanticTrendsAnalysis(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] string trendType = "all",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _insights.GetSemanticTrendsAnalysisAsync(fromDate, toDate, trendType, cancellationToken);
            return Ok(ApiResponse<PagedResult<SemanticTrendAnalysisDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic trends analysis");
            return StatusCode(500, ApiResponse<PagedResult<SemanticTrendAnalysisDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("analytics/performance-metrics")]
    public async Task<ActionResult<ApiResponse<SemanticPerformanceMetricsDto>>> GetSemanticPerformanceMetrics(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _insights.GetSemanticPerformanceMetricsAsync(fromDate, toDate, cancellationToken);
            return Ok(ApiResponse<SemanticPerformanceMetricsDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic performance metrics");
            return StatusCode(500, ApiResponse<SemanticPerformanceMetricsDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("analysis/recent")]
    public async Task<ActionResult<ApiResponse<PagedResult<SemanticAnalysisResultDto>>>> GetRecentAnalyses(
        [FromQuery] int limit = 100,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 500);
            _logger.LogInformation("Getting recent semantic analyses with limit {Limit}", limit);

            var result = await _insights.GetRecentAnalysesAsync(limit, cancellationToken);

            return Ok(ApiResponse<PagedResult<SemanticAnalysisResultDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent semantic analyses");
            return StatusCode(500, ApiResponse<PagedResult<SemanticAnalysisResultDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("clusters/top")]
    public async Task<ActionResult<ApiResponse<PagedResult<SemanticClusterDto>>>> GetTopClusters(
        [FromQuery] int limit = 10,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 200);
            _logger.LogInformation("Getting top semantic clusters with limit {Limit}", limit);

            var result = await _insights.GetTopClustersAsync(limit, cancellationToken);

            return Ok(ApiResponse<PagedResult<SemanticClusterDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting top semantic clusters");
            return StatusCode(500, ApiResponse<PagedResult<SemanticClusterDto>>.InternalError("An internal error occurred."));
        }
    }
}
