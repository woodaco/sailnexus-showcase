using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
/// Market-intelligence surface — comprehensive market analysis, segment
/// insights, forecasting, competitive analysis, and insight generation.
/// PRO+ SUBSCRIPTION REQUIRED for every endpoint. URLs preserved
/// byte-for-byte under <c>/api/semanticintelligence/market-intelligence</c>.
///
/// SignalR fan-out for market events happens inside the
/// `scraper:semantic` stream consumer via
/// <see cref="ISemanticBroadcaster.BroadcastMarketUpdateAsync"/>.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize]
public class SemanticIntelligenceMarketController : ApiControllerBase
{
    private readonly ISemanticAnalysisOrchestrator _orchestrator;
    private readonly IMarketIntelligenceManager _marketIntelligence;
    private readonly ISemanticInsightsManager _insights;
    private readonly ILogger<SemanticIntelligenceMarketController> _logger;

    public SemanticIntelligenceMarketController(
        ISemanticAnalysisOrchestrator orchestrator,
        IMarketIntelligenceManager marketIntelligence,
        ISemanticInsightsManager insights,
        ILogger<SemanticIntelligenceMarketController> logger)
    {
        _orchestrator = orchestrator;
        _marketIntelligence = marketIntelligence;
        _insights = insights;
        _logger = logger;
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("market-intelligence/analyze")]
    public async Task<ActionResult<ApiResponse<MarketIntelligenceResultDto?>>> RunMarketIntelligenceAnalysis(
        [FromBody] MarketIntelligenceRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Running market intelligence analysis");

            var result = await _orchestrator.RunMarketIntelligenceAnalysisAsync(
                request.ScraperRunId,
                request.ScraperId,
                request.MarketData,
                request.AnalysisScope,
                cancellationToken
            );

            // Python emits the real market-update envelope on
            // `scraper:semantic` once analysis completes; the consumer fans
            // out via ISemanticBroadcaster.BroadcastMarketUpdateAsync.

            return Ok(ApiResponse<MarketIntelligenceResultDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running market intelligence analysis");
            return StatusCode(500, ApiResponse<MarketIntelligenceResultDto?>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get market segment insights.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("market-intelligence/segment/{segmentName}")]
    public async Task<ActionResult<ApiResponse<MarketSegmentDto?>>> GetMarketSegmentInsights(
        string segmentName,
        [FromQuery] string segmentType = "boat_type",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _marketIntelligence.GetMarketSegmentInsightsAsync(segmentName, segmentType, cancellationToken);
            return Ok(ApiResponse<MarketSegmentDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market segment insights");
            return StatusCode(500, ApiResponse<MarketSegmentDto?>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get market forecast.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("market-intelligence/forecast/{marketCategory}")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketForecastDto>>>> GetMarketForecast(
        string marketCategory,
        [FromQuery] int forecastDays = 30,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            forecastDays = Math.Clamp(forecastDays, 1, 365);
            var result = await _marketIntelligence.GetMarketForecastAsync(marketCategory, forecastDays, cancellationToken);
            return Ok(ApiResponse<PagedResult<MarketForecastDto>>.Ok(result.ToPagedResult(page, pageSize, maxPageSize: 365)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market forecast");
            return StatusCode(500, ApiResponse<PagedResult<MarketForecastDto>>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get competitive analysis.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("market-intelligence/competitive-analysis")]
    public async Task<ActionResult<ApiResponse<CompetitiveAnalysisDto>>> GetCompetitiveAnalysis(
        [FromBody] List<string> competitorIds,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _marketIntelligence.GetCompetitiveAnalysisAsync(competitorIds, cancellationToken);
            return Ok(ApiResponse<CompetitiveAnalysisDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting competitive analysis");
            return StatusCode(500, ApiResponse<CompetitiveAnalysisDto>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get all market segments with insights.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("market-intelligence/segments")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketSegmentDto>>>> GetAllMarketSegments(
        [FromQuery] string? segmentType = null,
        [FromQuery] int limit = 50,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 200);
            _logger.LogInformation("Getting all market segments of type {SegmentType}", segmentType ?? "all");

            var result = await _insights.GetAllMarketSegmentsAsync(segmentType, limit, cancellationToken);

            return Ok(ApiResponse<PagedResult<MarketSegmentDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all market segments");
            return StatusCode(500, ApiResponse<PagedResult<MarketSegmentDto>>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Generate market intelligence insights.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("market-intelligence/generate-insights")]
    public async Task<ActionResult<ApiResponse<MarketIntelligenceResultDto>>> GenerateMarketInsights(
        [FromBody] GenerateInsightsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Generating market intelligence insights for scraper {ScraperId}", request.ScraperId);

            var result = await _orchestrator.RunMarketIntelligenceAnalysisAsync(
                request.ScraperRunId ?? 0,
                request.ScraperId,
                request.MarketData ?? new List<Dictionary<string, object>>(),
                request.AnalysisScope ?? "comprehensive",
                cancellationToken
            );

            // Real-time market-insight events are emitted by the Python
            // worker on `scraper:semantic`; the stream consumer fans out
            // via ISemanticBroadcaster.

            return Ok(ApiResponse<MarketIntelligenceResultDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market intelligence insights");
            return StatusCode(500, ApiResponse<MarketIntelligenceResultDto>.InternalError("An internal error occurred."));
        }
    }
}
