using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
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
/// Core semantic-intelligence analysis surface — clustering, comprehensive
/// analysis, readiness, batch and per-analysis lifecycle. The wider semantic
/// intelligence family is split into per-resource controllers:
///   <list type="bullet">
///     <item><c>SemanticIntelligenceAdminController</c> — health, diagnostics, configuration, validate-setup, optimization probes</item>
///     <item><c>SemanticIntelligenceAnalyticsController</c> — dashboard, analytics, recent analyses, top clusters</item>
///     <item><c>SemanticIntelligenceMarketController</c> — market-intelligence/*</item>
///     <item><c>SemanticIntelligenceRecommendationsController</c> — recommendations/*, interactions/*, rejections/*</item>
///     <item><c>SemanticIntelligenceLearningController</c> — adaptive-learning/* and learning/*</item>
///   </list>
/// All siblings share <c>/api/semanticintelligence</c> as the URL prefix so the
/// frontend contract is identical to the pre-T-0687 partial-class scheme.
///
/// PRO+ SUBSCRIPTION REQUIRED for AI-powered endpoints (see [RequireSubscriptionFeature]).
///
/// SignalR fan-out happens inside the <c>scraper:semantic</c> stream
/// consumer via <see cref="ISemanticBroadcaster"/>; this controller never
/// broadcasts directly. The Python worker emits real status events as the
/// analysis runs; trigger-side announcements would duplicate those.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize]
public class SemanticIntelligenceController : ApiControllerBase
{
    private readonly ISemanticReadinessManager _readiness;
    private readonly IPythonSemanticHealthManager _health;
    private readonly ISemanticAnalysisOrchestrator _orchestrator;
    private readonly ISemanticAnalysisLifecycle _lifecycle;
    private readonly ISemanticDataOpsManager _dataOps;
    private readonly ILogger<SemanticIntelligenceController> _logger;

    public SemanticIntelligenceController(
        ISemanticReadinessManager readiness,
        IPythonSemanticHealthManager health,
        ISemanticAnalysisOrchestrator orchestrator,
        ISemanticAnalysisLifecycle lifecycle,
        ISemanticDataOpsManager dataOps,
        ILogger<SemanticIntelligenceController> logger)
    {
        _readiness = readiness;
        _health = health;
        _orchestrator = orchestrator;
        _lifecycle = lifecycle;
        _dataOps = dataOps;
        _logger = logger;
    }

    [HttpPost("analyze-all-listings")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<AnalyzeAllListingsResponse>>> AnalyzeAllExistingListings(
        [FromBody] AnalyzeAllListingsRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Manual semantic analysis triggered for all existing boat listings");

            // Get count of boat listings to provide feedback
            var listingCount = await _readiness.GetBoatListingCountAsync(cancellationToken);

            if (listingCount == 0)
            {
                return BadRequest(ApiResponse<AnalyzeAllListingsResponse>.ValidationError(
                    "No boat listings in database to analyze. Run a scraper first to get boat data."));
            }

            // Extract values before the lambda (Hangfire doesn't support null-coalescing in expression trees)
            var maxListings = request?.MaxListings ?? 1000;
            var analysisTypes = request?.AnalysisTypes ?? new[] { "clustering", "market-analysis", "recommendations" };

            // Enqueue the background job for async processing. The job
            // publishes status to the `scraper:semantic` stream; the consumer
            // (ISemanticBroadcaster) fans out to SignalR.
            var jobId = Hangfire.BackgroundJob.Enqueue<Jobs.SemanticAnalysisTriggerJob>(
                job => job.AnalyzeAllListingsAsync(maxListings, analysisTypes));

            return Ok(ApiResponse<AnalyzeAllListingsResponse>.Ok(new AnalyzeAllListingsResponse
            {
                Success = true,
                Message = $"Semantic analysis queued for up to {Math.Min(listingCount, maxListings)} listings",
                ListingCount = listingCount,
                JobId = jobId,
                AnalysisTypes = analysisTypes
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering manual semantic analysis");
            return StatusCode(500, ApiResponse<AnalyzeAllListingsResponse>.InternalError(
                "An internal error occurred while triggering analysis."));
        }
    }

    // Deliberately any signed-in user (not Admin): /app/market-map reads the
    // listing count from here. It exposes only aggregate counts and a
    // service-connected flag.
    [HttpGet("readiness")]
    public async Task<ActionResult<ApiResponse<SemanticReadinessResponse>>> GetSemanticReadiness(CancellationToken cancellationToken = default)
    {
        try
        {
            var listingCount = await _readiness.GetBoatListingCountAsync(cancellationToken);
            var pythonConnected = await _health.TestPythonServiceConnectionAsync(cancellationToken);
            var lastAnalysis = await _readiness.GetLastSemanticAnalysisTimeAsync(cancellationToken);
            var clusterCount = await _readiness.GetClusterCountAsync(cancellationToken);

            return Ok(ApiResponse<SemanticReadinessResponse>.Ok(new SemanticReadinessResponse
            {
                BoatListingsCount = listingCount,
                PythonServiceConnected = pythonConnected,
                LastAnalysisTime = lastAnalysis,
                ClusterCount = clusterCount,
                IsReady = listingCount > 0 && pythonConnected,
                Message = GetReadinessMessage(listingCount, pythonConnected, clusterCount)
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic readiness");
            return StatusCode(500, ApiResponse<SemanticReadinessResponse>.InternalError("Error checking readiness."));
        }
    }

    private static string GetReadinessMessage(int listingCount, bool pythonConnected, int clusterCount)
    {
        if (!pythonConnected)
            return "Python service is not connected. Start the Python scraper service first.";
        if (listingCount == 0)
            return "No boat listings in database. Run a scraper to collect boat data first.";
        if (clusterCount == 0)
            return $"{listingCount} listings ready for analysis. Click 'Analyze All Listings' to bootstrap semantic intelligence.";
        return $"System active: {clusterCount} clusters from {listingCount} listings.";
    }

    [HttpPost("analyze/comprehensive")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<TriggerSemanticAnalysisResponse>>> TriggerComprehensiveAnalysis(
        [FromBody] TriggerSemanticAnalysisRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Triggering comprehensive semantic analysis for scraper {ScraperId}", request.ScraperId);

            var response = await _orchestrator.TriggerSemanticAnalysisAsync(request, cancellationToken);

            // Python emits `scraper:semantic` progress/start envelopes as the
            // analysis runs; the consumer fans out via ISemanticBroadcaster.
            // No controller-side announcement.

            return Ok(ApiResponse<TriggerSemanticAnalysisResponse>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering comprehensive semantic analysis");
            return StatusCode(500, ApiResponse<TriggerSemanticAnalysisResponse>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("clustering/analyze")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<SemanticClusterDto?>>> RunSemanticClustering(
        [FromBody] SemanticClusteringRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Running semantic clustering for scraper {ScraperId}", request.ScraperId);

            var result = await _orchestrator.RunSemanticClusteringAsync(
                request.ScraperRunId,
                request.ScraperId,
                request.ContentItems,
                request.Configuration,
                cancellationToken
            );

            // Clustering runs on the Python side; real-time updates arrive
            // through the `scraper:semantic` stream consumer.

            return Ok(ApiResponse<SemanticClusterDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running semantic clustering");
            return StatusCode(500, ApiResponse<SemanticClusterDto?>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("clustering/boats")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> TriggerBoatClustering(
        [FromBody] BoatClusteringRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Triggering boat clustering for {Count} boats", request.BoatListings.Count);

            var success = await _orchestrator.TriggerBoatClusteringAsync(
                request.ScraperRunId,
                request.ScraperId,
                request.BoatListings,
                cancellationToken
            );

            // Clustering progress arrives through the `scraper:semantic`
            // stream consumer; no trigger-side broadcast here.

            return Ok(ApiResponse<bool>.Ok(success));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering boat clustering");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("trigger-analysis")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<TriggerAnalysisResponse>>> TriggerAnalysis([FromBody] TriggerAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Triggering analysis for scraper run {ScraperRunId}, scraper {ScraperId}",
                request.ScraperRunId, request.ScraperId);

            // Map to existing analysis
            var comprehensiveRequest = new TriggerSemanticAnalysisRequest
            {
                ScraperId = request.ScraperId,
                ScraperRunId = request.ScraperRunId,
                AnalysisTypes = new List<string> { request.AnalysisType },
                RequestId = Guid.NewGuid().ToString()
            };

            var result = await TriggerComprehensiveAnalysis(comprehensiveRequest, cancellationToken);

            return Ok(ApiResponse<TriggerAnalysisResponse>.Ok(new TriggerAnalysisResponse(comprehensiveRequest.RequestId)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering analysis");
            return StatusCode(500, ApiResponse<TriggerAnalysisResponse>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("analysis/{analysisId}/progress")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<Dictionary<string, object>>>> GetAnalysisProgress(string analysisId, CancellationToken cancellationToken = default)
    {
        try
        {
            var progress = await _lifecycle.GetAnalysisProgressAsync(analysisId, cancellationToken);
            return Ok(ApiResponse<Dictionary<string, object>>.Ok(progress ?? new Dictionary<string, object> { ["stage"] = "unknown", ["percent"] = 0, ["message"] = "Analysis not found" }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting analysis progress for {AnalysisId}", analysisId);
            return StatusCode(500, ApiResponse<Dictionary<string, object>>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("batch-analysis")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BatchAnalysisResponse>>> RunBatchAnalysis([FromBody] BatchAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Running batch analysis for {RunCount} scraper runs with types: {Types}",
                request.ScraperRunIds.Count, string.Join(", ", request.AnalysisTypes));

            var result = await _dataOps.RunBatchSemanticAnalysisAsync(
                request.ScraperRunIds,
                request.AnalysisTypes,
                request.Configuration,
                cancellationToken);

            return Ok(ApiResponse<BatchAnalysisResponse>.Ok(new BatchAnalysisResponse(result)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running batch analysis");
            return StatusCode(500, ApiResponse<BatchAnalysisResponse>.InternalError("An internal error occurred."));
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────
// Request / response DTOs shared across the semantic-intelligence family.
// Live here next to the canonical controller so call-sites in sibling
// controllers (Admin / Analytics / Market / Recommendations / Learning)
// resolve to one definition. Same shapes as before T-0687 — wire-format
// preserved.
// ─────────────────────────────────────────────────────────────────────────

public class SemanticClusteringRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public List<Dictionary<string, object>> ContentItems { get; set; } = new();
    public Dictionary<string, object>? Configuration { get; set; }
}

public class BoatClusteringRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public List<Dictionary<string, object>> BoatListings { get; set; } = new();
}

public class MarketIntelligenceRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public List<Dictionary<string, object>> MarketData { get; set; } = new();
    public string AnalysisScope { get; set; } = "comprehensive";
}

public class SemanticRecommendationRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public Dictionary<string, object> UserPreferences { get; set; } = new();
    public string RecommendationType { get; set; } = "personalized";
    public string Context { get; set; } = "buyer";
    public int MaxRecommendations { get; set; } = 10;
}

public class RecommendationInteractionRequest
{
    public int RecommendationItemId { get; set; }
    public string InteractionType { get; set; } = "";
    public Dictionary<string, object>? Metadata { get; set; }
}

public class SemanticInsightsReportRequest
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public List<int>? ScraperIds { get; set; }
}

public class TriggerAnalysisRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public string AnalysisType { get; set; } = "comprehensive";
}

public class GenerateInsightsRequest
{
    public int? ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public List<Dictionary<string, object>>? MarketData { get; set; }
    public string? AnalysisScope { get; set; }
}

public class ScraperOptimizationResultDto
{
    public bool Success { get; set; }
    public int ScraperId { get; set; }
    public DateTime OptimizedAt { get; set; }
    public string Message { get; set; } = "";
    public Dictionary<string, object>? OptimizationDetails { get; set; }
}

public class LearningRuleApplicationResultDto
{
    public bool Success { get; set; }
    public int RuleId { get; set; }
    public DateTime AppliedAt { get; set; }
    public string Message { get; set; } = "";
    public Dictionary<string, object>? ApplicationDetails { get; set; }
}

public class AnalyzeAllListingsRequest
{
    public int MaxListings { get; set; } = 1000;
    public string[] AnalysisTypes { get; set; } = new[] { "clustering", "market-analysis", "recommendations" };
}

public class AnalyzeAllListingsResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ListingCount { get; set; }
    public string? JobId { get; set; }
    public string[]? AnalysisTypes { get; set; }
}

public class SemanticReadinessResponse
{
    public int BoatListingsCount { get; set; }
    public bool PythonServiceConnected { get; set; }
    public DateTime? LastAnalysisTime { get; set; }
    public int ClusterCount { get; set; }
    public bool IsReady { get; set; }
    public string Message { get; set; } = "";
}

// Interaction Sync DTOs

public class InteractionSyncResponse
{
    public bool Success { get; set; }
    public List<UserInteractionDto> Interactions { get; set; } = new();
    public int TotalCount { get; set; }
    public DateTime SyncedAt { get; set; }
    public DateTime Since { get; set; }
    public string? Error { get; set; }
}

public class UserRejectionsResponse
{
    public bool Success { get; set; }
    public string UserId { get; set; } = "";
    public List<UserRejectionDto> Rejections { get; set; } = new();
    public List<int> RejectedBoatIds { get; set; } = new();
    public int TotalCount { get; set; }
    public string? Error { get; set; }
}

public class RecordRejectionRequest
{
    public int BoatListingId { get; set; }
    public int? RecommendationItemId { get; set; }
    public string? Reason { get; set; }
    public string? RejectionCategory { get; set; }
    public string? Source { get; set; }
}

public class RejectionRecordResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
}

public class RecordInteractionRequest
{
    public int BoatListingId { get; set; }
    public string InteractionType { get; set; } = "";
    public decimal? InteractionScore { get; set; }
    public int? RecommendationItemId { get; set; }
    public string? Source { get; set; }
    public string? SessionId { get; set; }
}

public class InteractionRecordResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
}

public class UserInteractionsResponse
{
    public bool Success { get; set; }
    public string UserId { get; set; } = "";
    public List<UserInteractionDto> Interactions { get; set; } = new();
    public int TotalCount { get; set; }
    public string? Error { get; set; }
}

public class BatchAnalysisRequest
{
    public List<int> ScraperRunIds { get; set; } = new();
    public List<string> AnalysisTypes { get; set; } = new() { "clustering" };
    public Dictionary<string, object>? Configuration { get; set; }
}

public record TriggerAnalysisResponse(string AnalysisId);
public record BatchAnalysisResponse(Dictionary<string, int> Results);
