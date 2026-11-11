using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Market;
using SailNexus.Filters;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.Enums;
using SailNexus.DTOs.Semantic;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Market;
using MarketDto = SailNexus.DTOs.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;

namespace SailNexus.Controllers.Analytics;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
[AnalyticsMetrics]
public class MarketController : ControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface to the
    // IBoatListingMarketManager slice (only GetMarketStatsAsync /
    // GetMarketAnalysisAsync are used here).
    private readonly IBoatListingMarketManager _boatListingMarket;
    // T-0688 Wave F: narrowed from the old 10-method IMarketAnalysisManager to
    // the 8 narrow managers split out of the god-class. Each endpoint reaches
    // through the single interface that owns its method.
    private readonly IMarketTrendAnalysisManager _trendAnalysisManager;
    private readonly IMarketSegmentsManager _segmentsManager;
    private readonly IMarketDemandManager _demandManager;
    private readonly ICompetitiveAnalysisManager _competitiveAnalysisManager;
    private readonly IInventoryAnalysisManager _inventoryAnalysisManager;
    private readonly IMarketOpportunitiesManager _opportunitiesManager;
    private readonly IMarketDashboardManager _dashboardManager;
    private readonly IMarketReportManager _reportManager;
    private readonly IMarketIntelligenceManager _marketIntelligence;
    // T-0688 Wave C: narrowed from the old 14-method IAnalyticsManager to the
    // single-method ISegmentFilterResolver (only LoadSegmentFilterAsync was used).
    private readonly ISegmentFilterResolver _segmentResolver;
    private readonly IMarketContextService _marketContextService;
    private readonly ILlmSearchAndExtractClient _llmSearch;
    private readonly IUserService _userService;
    private readonly ILogger<MarketController> _logger;

    public MarketController(
        IBoatListingMarketManager boatListingMarket,
        IMarketTrendAnalysisManager trendAnalysisManager,
        IMarketSegmentsManager segmentsManager,
        IMarketDemandManager demandManager,
        ICompetitiveAnalysisManager competitiveAnalysisManager,
        IInventoryAnalysisManager inventoryAnalysisManager,
        IMarketOpportunitiesManager opportunitiesManager,
        IMarketDashboardManager dashboardManager,
        IMarketReportManager reportManager,
        IMarketIntelligenceManager marketIntelligence,
        ISegmentFilterResolver segmentResolver,
        IMarketContextService marketContextService,
        ILlmSearchAndExtractClient llmSearch,
        IUserService userService,
        ILogger<MarketController> logger)
    {
        _boatListingMarket = boatListingMarket;
        _trendAnalysisManager = trendAnalysisManager;
        _segmentsManager = segmentsManager;
        _demandManager = demandManager;
        _competitiveAnalysisManager = competitiveAnalysisManager;
        _inventoryAnalysisManager = inventoryAnalysisManager;
        _opportunitiesManager = opportunitiesManager;
        _dashboardManager = dashboardManager;
        _reportManager = reportManager;
        _marketIntelligence = marketIntelligence;
        _segmentResolver = segmentResolver;
        _marketContextService = marketContextService;
        _llmSearch = llmSearch;
        _userService = userService;
        _logger = logger;
    }

    /// <summary>
    /// Deep boat research via the Python LLM's tool-calling agent.
    /// Orchestrates web search, sailing forums, reviews, history, and market
    /// data to produce an AI-authored narrative answer. Powers the Market tab
    /// "Deeper research" button next to the Fair-Price Calculator.
    /// </summary>
    [HttpPost("research-boat")]
    [ProducesResponseType(typeof(BoatResearchResponse), 200)]
    [EnableRateLimiting("StandardPolicy")]
    public async Task<ActionResult<ApiResponse<BoatResearchResponse>>> ResearchBoat(
        [FromBody] BoatResearchRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request?.BoatMake))
        {
            return BadRequest(ApiResponse<BoatResearchResponse>.ValidationError("BoatMake is required."));
        }

        try
        {
            var response = await _llmSearch.ResearchBoatAsync(request);
            return Ok(ApiResponse<BoatResearchResponse>.Ok(response));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499, ApiResponse<BoatResearchResponse>.Fail("Research cancelled.", "REQUEST_CANCELLED"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running boat research for {Make} {Model}", request.BoatMake, request.BoatModel);
            return StatusCode(500, ApiResponse<BoatResearchResponse>.InternalError("Research request failed."));
        }
    }

    /// <summary>
    /// LLM-authored market narrative: prose summary, insights, buying tips,
    /// red flags, buying-window guidance, and source citations — all scoped
    /// to an optional saved-search segment. Caches 30 minutes server-side.
    /// Falls back to a stats-only view when the LLM is unreachable.
    /// </summary>
    [HttpPost("context-narrative")]
    [ProducesResponseType(typeof(MarketContext), 200)]
    public async Task<ActionResult<ApiResponse<MarketContext>>> GetContextNarrative(
        [FromBody] MarketContextNarrativeRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var query = await BuildMarketQueryAsync(request?.SavedSearchId);
            var context = await _marketContextService.GetAsync(query, cancellationToken);
            return Ok(ApiResponse<MarketContext>.Ok(context));
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499, ApiResponse<MarketContext>.Fail("Request cancelled.", "REQUEST_CANCELLED"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market context narrative");
            return StatusCode(500, ApiResponse<MarketContext>.InternalError("Failed to generate market narrative."));
        }
    }

    private async Task<MarketQuery> BuildMarketQueryAsync(int? savedSearchId)
    {
        if (!savedSearchId.HasValue || savedSearchId.Value <= 0)
        {
            return new MarketQuery(
                MinPrice: null,
                MaxPrice: null,
                MinLengthFt: null,
                MaxLengthFt: null,
                Make: null,
                Model: null,
                Locations: Array.Empty<string>(),
                TopCount: 10);
        }

        var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            throw new UnauthorizedAccessException("Saved-search segment requires authenticated user.");
        }

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var segment = await _segmentResolver.LoadSegmentFilterAsync(userId, savedSearchId.Value);
        if (segment == null)
        {
            return new MarketQuery(null, null, null, null, null, null, Array.Empty<string>(), 10);
        }

        return new MarketQuery(
            MinPrice: segment.MinPrice,
            MaxPrice: segment.MaxPrice,
            MinLengthFt: segment.MinLength,
            MaxLengthFt: segment.MaxLength,
            Make: segment.Make,
            Model: segment.Model,
            Locations: string.IsNullOrWhiteSpace(segment.Location)
                ? Array.Empty<string>()
                : new[] { segment.Location },
            TopCount: 10);
    }

    public class MarketContextNarrativeRequest
    {
        public int? SavedSearchId { get; set; }
    }

    [HttpGet("insights")]
    public async Task<ActionResult<ApiResponse<MarketStatsResponse>>> GetMarketInsights()
    {
        try
        {
            _logger.LogInformation("Retrieving market insights");

            var marketStats = await _boatListingMarket.GetMarketStatsAsync();

            _logger.LogInformation("Successfully retrieved market insights: {TotalListings} listings, avg price ${AvgPrice}",
                marketStats.TotalListings, marketStats.AvgPrice);

            return Ok(ApiResponse<MarketStatsResponse>.Ok(marketStats, "Market insights retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market insights");
            return StatusCode(500, ApiResponse<MarketStatsResponse>.InternalError("An error occurred while retrieving market insights."));
        }
    }

    [HttpPost("analysis")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<MarketAnalysisResult>>> GetMarketAnalysis(
        [FromBody] MarketAnalysisRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<MarketAnalysisResult>.ValidationError("Invalid request."));
            }

            _logger.LogInformation("Retrieving market analysis: {@Request}", request);

            var analysis = await _boatListingMarket.GetMarketAnalysisAsync(request);

            _logger.LogInformation("Successfully retrieved market analysis with {TotalListings} listings",
                analysis.TotalListings);

            return Ok(ApiResponse<MarketAnalysisResult>.Ok(analysis, "Market analysis retrieved successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<MarketAnalysisResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market analysis");
            return StatusCode(500, ApiResponse<MarketAnalysisResult>.InternalError("An error occurred while retrieving market analysis."));
        }
    }

    [HttpGet("trends")]
    public async Task<ActionResult<ApiResponse<MarketTrendsDto>>> GetMarketTrends(
        [FromQuery] int days = 30,
        [FromQuery] string? segment = null,
        [FromQuery] string? location = null)
    {
        try
        {
            if (days < 1 || days > 365)
            {
                return BadRequest(ApiResponse<MarketTrendsDto>.ValidationError("Days parameter must be between 1 and 365"));
            }

            _logger.LogInformation("Retrieving market trends for {Days} days, segment: {Segment}, location: {Location}",
                days, segment, location);

            var trends = await _trendAnalysisManager.GetMarketTrendsAsync(days, segment, location);

            return Ok(ApiResponse<MarketTrendsDto>.Ok(trends, "Market trends retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market trends");
            return StatusCode(500, ApiResponse<MarketTrendsDto>.InternalError("An error occurred while retrieving market trends."));
        }
    }

    [HttpPost("price-predictions")]
    public async Task<ActionResult<ApiResponse<MarketDto.PricePredictionDto>>> GetPricePredictions(
        [FromBody] PricePredictionRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<MarketDto.PricePredictionDto>.ValidationError("Invalid request."));
            }

            _logger.LogInformation("Generating price predictions: {@Request}", request);

            var predictions = await _trendAnalysisManager.GetPricePredictionsAsync(request);

            return Ok(ApiResponse<MarketDto.PricePredictionDto>.Ok(predictions, "Price predictions generated successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<MarketDto.PricePredictionDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating price predictions");
            return StatusCode(500, ApiResponse<MarketDto.PricePredictionDto>.InternalError("An error occurred while generating price predictions."));
        }
    }

    // Route is "segment-metrics", NOT "segments": the dedicated
    // MarketSegmentsController owns GET api/market/segments (the MarketWatch
    // typeahead). Both mapping the same path threw AmbiguousMatchException and
    // 500'd both endpoints. This analytics action (segmentName/count/marketShare
    // for the Market Analysis page) lives at its own path.
    [HttpGet("segment-metrics")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<List<SemanticDto.MarketSegmentDto>>>> GetMarketSegments(
        [FromQuery] bool includeMetrics = true)
    {
        try
        {
            _logger.LogInformation("Retrieving market segments, includeMetrics: {IncludeMetrics}", includeMetrics);

            var segments = await _segmentsManager.GetMarketSegmentsAsync(includeMetrics);

            return Ok(ApiResponse<List<SemanticDto.MarketSegmentDto>>.Ok(segments, "Market segments retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market segments");
            return StatusCode(500, ApiResponse<List<SemanticDto.MarketSegmentDto>>.InternalError("An error occurred while retrieving market segments."));
        }
    }

    [HttpPost("demand-analysis")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<DemandAnalysisDto>>> GetDemandAnalysis(
        [FromBody] DemandAnalysisRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<DemandAnalysisDto>.ValidationError("Invalid request."));
            }

            _logger.LogInformation("Analyzing demand: {@Request}", request);

            var demandAnalysis = await _demandManager.GetDemandAnalysisAsync(request);

            return Ok(ApiResponse<DemandAnalysisDto>.Ok(demandAnalysis, "Demand analysis completed successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DemandAnalysisDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing demand");
            return StatusCode(500, ApiResponse<DemandAnalysisDto>.InternalError("An error occurred while analyzing demand."));
        }
    }

    [HttpPost("competitive-analysis")]
    public async Task<ActionResult<ApiResponse<SemanticDto.CompetitiveAnalysisDto>>> GetCompetitiveAnalysis(
        [FromBody] MarketDto.CompetitiveAnalysisRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<SemanticDto.CompetitiveAnalysisDto>.ValidationError("Invalid request."));
            }

            _logger.LogInformation("Performing competitive analysis: {@Request}", request);

            var analysis = await _competitiveAnalysisManager.GetCompetitiveAnalysisAsync(request);

            return Ok(ApiResponse<SemanticDto.CompetitiveAnalysisDto>.Ok(analysis, "Competitive analysis completed successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<SemanticDto.CompetitiveAnalysisDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing competitive analysis");
            return StatusCode(500, ApiResponse<SemanticDto.CompetitiveAnalysisDto>.InternalError("An error occurred while performing competitive analysis."));
        }
    }

    [HttpGet("inventory-analysis")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<InventoryAnalysisDto>>> GetInventoryAnalysis(
        [FromQuery] string? location = null,
        [FromQuery] string? manufacturer = null,
        [FromQuery] int? minYear = null,
        [FromQuery] int? maxYear = null)
    {
        try
        {
            _logger.LogInformation("Analyzing inventory: location={Location}, manufacturer={Manufacturer}, years={MinYear}-{MaxYear}",
                location, manufacturer, minYear, maxYear);

            var analysis = await _inventoryAnalysisManager.GetInventoryAnalysisAsync(location, manufacturer, minYear, maxYear);

            return Ok(ApiResponse<InventoryAnalysisDto>.Ok(analysis, "Inventory analysis completed successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing inventory");
            return StatusCode(500, ApiResponse<InventoryAnalysisDto>.InternalError("An error occurred while analyzing inventory."));
        }
    }

    [HttpGet("seasonal-patterns")]
    public async Task<ActionResult<ApiResponse<SeasonalPatternsDto>>> GetSeasonalPatterns(
        [FromQuery] int years = 3,
        [FromQuery] string? category = null)
    {
        try
        {
            if (years < 1 || years > 10)
            {
                return BadRequest(ApiResponse<SeasonalPatternsDto>.ValidationError("Years parameter must be between 1 and 10"));
            }

            _logger.LogInformation("Analyzing seasonal patterns for {Years} years, category: {Category}", years, category);

            var patterns = await _inventoryAnalysisManager.GetSeasonalPatternsAsync(years, category);

            return Ok(ApiResponse<SeasonalPatternsDto>.Ok(patterns, "Seasonal patterns analysis completed successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing seasonal patterns");
            return StatusCode(500, ApiResponse<SeasonalPatternsDto>.InternalError("An error occurred while analyzing seasonal patterns."));
        }
    }

    [HttpPost("opportunities")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<MarketOpportunityDto>>> GetMarketOpportunities(
        [FromBody] MarketOpportunityRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<MarketOpportunityDto>.ValidationError("Invalid request."));
            }

            _logger.LogInformation("Analyzing market opportunities: {@Request}", request);

            var opportunities = await _opportunitiesManager.GetMarketOpportunitiesAsync(request);

            return Ok(ApiResponse<MarketOpportunityDto>.Ok(opportunities, "Market opportunities analysis completed successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<MarketOpportunityDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing market opportunities");
            return StatusCode(500, ApiResponse<MarketOpportunityDto>.InternalError("An error occurred while analyzing market opportunities."));
        }
    }

    [HttpGet("sentiment")]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<MarketSentimentDto>>> GetMarketSentiment(
        [FromQuery] int days = 30,
        [FromQuery] string? category = null)
    {
        try
        {
            if (days < 1 || days > 180)
            {
                return BadRequest(ApiResponse<MarketSentimentDto>.ValidationError("Days parameter must be between 1 and 180"));
            }

            _logger.LogInformation("Analyzing market sentiment for {Days} days, category: {Category}", days, category);

            var sentiment = await _marketIntelligence.GetMarketSentimentAsync(days, category);

            var message = sentiment.SentimentLabel == "InsufficientData"
                ? "Insufficient listing data to compute sentiment for the requested window."
                : "Market sentiment analysis completed successfully";
            return Ok(ApiResponse<MarketSentimentDto>.Ok(sentiment, message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing market sentiment");
            return StatusCode(500, ApiResponse<MarketSentimentDto>.InternalError("An error occurred while analyzing market sentiment."));
        }
    }

    [HttpGet("dashboard")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<MarketDashboardDto>>> GetMarketDashboard()
    {
        try
        {
            _logger.LogInformation("Retrieving market dashboard data");

            var dashboard = await _dashboardManager.GetMarketDashboardAsync();

            return Ok(ApiResponse<MarketDashboardDto>.Ok(dashboard, "Market dashboard data retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market dashboard");
            return StatusCode(500, ApiResponse<MarketDashboardDto>.InternalError("An error occurred while retrieving market dashboard data."));
        }
    }

    [HttpPost("export")]
    [RequireSubscriptionFeature(SubscriptionFeatures.ExportExcelPdf)]
    public async Task<ActionResult> ExportMarketReport([FromBody] MarketReportExportRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            _logger.LogInformation("Exporting market report: {@Request}", request);

            var reportData = await _reportManager.GenerateMarketReportAsync(request);

            string contentType;
            string fileName;

            switch (request.Format)
            {
                case ExportFormat.Pdf:
                    contentType = "application/pdf";
                    fileName = $"market-report-{DateTime.Now:yyyyMMdd}.pdf";
                    break;
                case ExportFormat.Excel:
                    contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    fileName = $"market-report-{DateTime.Now:yyyyMMdd}.xlsx";
                    break;
                case ExportFormat.Csv:
                    contentType = "text/csv";
                    fileName = $"market-report-{DateTime.Now:yyyyMMdd}.csv";
                    break;
                default:
                    return BadRequest("Unsupported format. Use 'pdf', 'excel', or 'csv'.");
            }

            return File(reportData, contentType, fileName);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting market report");
            return StatusCode(500, "An error occurred while exporting market report.");
        }
    }
}
