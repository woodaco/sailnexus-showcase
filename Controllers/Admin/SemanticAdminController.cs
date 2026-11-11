using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Jobs;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Admin;

[ApiController]
[Route("api/admin/semantic")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class SemanticAdminController : ControllerBase
{
    private readonly IBoatIndexingService _indexingService;
    private readonly ISemanticSearchMetricsService _metricsService;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<SemanticAdminController> _logger;

    public SemanticAdminController(
        IBoatIndexingService indexingService,
        ISemanticSearchMetricsService metricsService,
        IBackgroundJobClient backgroundJobClient,
        ILogger<SemanticAdminController> logger)
    {
        _indexingService = indexingService;
        _metricsService = metricsService;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
    }

    /// <summary>
    /// Combined index health snapshot: SQL counts (active, indexed, stale, failed) plus
    /// Python /index-stats (Qdrant point count, embedding model).
    /// </summary>
    [HttpGet("health")]
    public async Task<ActionResult<ApiResponse<SemanticIndexHealth>>> GetHealth(CancellationToken ct)
    {
        var health = await _indexingService.GetHealthAsync(ct);
        return Ok(ApiResponse<SemanticIndexHealth>.Ok(health));
    }

    [HttpGet("search-metrics")]
    public async Task<ActionResult<ApiResponse<SemanticSearchMetricsDto>>> GetSearchMetrics(
        [FromQuery] int days = 7,
        CancellationToken ct = default)
    {
        var metrics = await _metricsService.GetMetricsAsync(days, ct);
        return Ok(ApiResponse<SemanticSearchMetricsDto>.Ok(metrics));
    }

    /// <summary>
    /// Enqueue the nightly reconcile job immediately. Useful after a deploy or when an operator
    /// notices drift between SQL and Qdrant point counts on the health card.
    /// </summary>
    [HttpPost("reconcile")]
    public ActionResult<ApiResponse<object>> TriggerReconcile()
    {
        var jobId = _backgroundJobClient.Enqueue<SemanticIndexReconcileJob>(j => j.RunAsync());
        _logger.LogInformation("Admin triggered semantic index reconcile (job {JobId})", jobId);
        return Accepted(ApiResponse<object>.Ok(new { jobId, message = "Reconcile job enqueued" }));
    }

    [HttpPost("full-reindex")]
    public ActionResult<ApiResponse<object>> TriggerFullReindex()
    {
        var jobId = _backgroundJobClient.Enqueue<InitialIndexBackfillJob>(j => j.RunAsync());
        _logger.LogWarning("Admin triggered FULL semantic index backfill (job {JobId}) — expensive operation", jobId);
        return Accepted(ApiResponse<object>.Ok(new { jobId, message = "Full reindex job enqueued" }));
    }
}
