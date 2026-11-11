using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Utilities;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// T-0425 + W10-11: Re-runs Make/Model case normalization across existing
/// Boat + BoatListing rows so historical data collapses onto the canonical
/// alias map. Idempotent — only writes rows that change.
///
/// <para>The full-table sweep is enqueued as a Hangfire job
/// (<see cref="BoatNormalizationJob"/>) and returns a <c>runId</c> so the
/// admin UI can poll <c>GET /runs/{runId}</c> for progress. The previous
/// synchronous implementation blocked the request for minutes on production-
/// size datasets.</para>
///
/// <para>The dry-run preview path remains synchronous because it only scans
/// (does not write) and the operator needs the result inline to decide
/// whether to apply.</para>
/// </summary>
[ApiController]
[Route("api/admin/boat-normalization")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class AdminBoatNormalizationController : ControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ICacheService _cache;
    private readonly ILogger<AdminBoatNormalizationController> _logger;

    public AdminBoatNormalizationController(
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        ICacheService cache,
        ILogger<AdminBoatNormalizationController> logger)
    {
        _context = context;
        _backgroundJobClient = backgroundJobClient;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Preview how many rows would change without writing. Synchronous —
    /// read-only and bounded by table size.
    /// </summary>
    [HttpGet("preview")]
    [ProducesResponseType(typeof(ApiResponse<NormalizationStats>), 200)]
    public async Task<ActionResult<ApiResponse<NormalizationStats>>> Preview(CancellationToken ct = default)
    {
        var stats = await ComputePreviewAsync(ct);
        return Ok(ApiResponse<NormalizationStats>.Ok(stats));
    }

    /// <summary>
    /// Enqueue a normalization sweep. Returns immediately with a runId; the
    /// caller polls <see cref="GetRun"/> for progress.
    /// </summary>
    [HttpPost("run")]
    [ProducesResponseType(typeof(ApiResponse<BoatNormalizationRunStartedDto>), 202)]
    public async Task<ActionResult<ApiResponse<BoatNormalizationRunStartedDto>>> Run(CancellationToken ct = default)
    {
        var runId = Guid.NewGuid().ToString("N");
        var initial = new BoatNormalizationRunProgressDto
        {
            RunId = runId,
            DryRun = false,
            Status = BoatNormalizationRunStatus.Pending,
            StartedAt = DateTime.UtcNow,
        };

        // Pre-write the Pending snapshot so the first poll always sees the
        // run even if the worker hasn't picked it up yet.
        await _cache.SetAsync(BoatNormalizationJob.ProgressKey(runId), initial, TimeSpan.FromHours(2), ct);

        var jobId = _backgroundJobClient.Enqueue<BoatNormalizationJob>(
            j => j.RunAsync(runId, false, CancellationToken.None));

        _logger.LogInformation(
            "Admin enqueued boat normalization run {RunId} (hangfire job {JobId})",
            runId, jobId);

        var payload = new BoatNormalizationRunStartedDto(runId, jobId, initial);
        return Accepted(ApiResponse<BoatNormalizationRunStartedDto>.Ok(payload, "Normalization run enqueued"));
    }

    /// <summary>
    /// Poll progress for a previously-enqueued run. Returns 404 once the
    /// progress key expires (2h after the run completes).
    /// </summary>
    [HttpGet("runs/{runId}")]
    [ProducesResponseType(typeof(ApiResponse<BoatNormalizationRunProgressDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<BoatNormalizationRunProgressDto>), 404)]
    public async Task<ActionResult<ApiResponse<BoatNormalizationRunProgressDto>>> GetRun(
        string runId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(runId))
        {
            return BadRequest(ApiResponse<BoatNormalizationRunProgressDto>.BadRequest("runId is required"));
        }

        var progress = await _cache.GetAsync<BoatNormalizationRunProgressDto>(
            BoatNormalizationJob.ProgressKey(runId), ct);

        if (progress is null)
        {
            return NotFound(ApiResponse<BoatNormalizationRunProgressDto>.NotFound(
                $"No normalization run found with id '{runId}' (may have expired)"));
        }

        return Ok(ApiResponse<BoatNormalizationRunProgressDto>.Ok(progress));
    }

    private async Task<NormalizationStats> ComputePreviewAsync(CancellationToken ct)
    {
        var stats = new NormalizationStats { DryRun = true };

        var listings = await _context.BoatListings
            .Where(b => b.Make != null || b.Model != null)
            .Select(b => new { b.Id, b.Make, b.Model })
            .ToListAsync(ct);

        foreach (var listing in listings)
        {
            var newMake = string.IsNullOrWhiteSpace(listing.Make)
                ? listing.Make
                : BoatDataNormalizer.NormalizeMake(listing.Make);
            var newModel = string.IsNullOrWhiteSpace(listing.Model)
                ? listing.Model
                : BoatDataNormalizer.NormalizeModel(listing.Model);

            if (newMake != listing.Make || newModel != listing.Model)
            {
                stats.ListingsUpdated++;
            }
        }
        stats.ListingsScanned = listings.Count;

        var boats = await _context.Boats
            .Where(b => b.Make != null || b.Model != null)
            .Select(b => new { b.Id, b.Make, b.Model })
            .ToListAsync(ct);

        foreach (var boat in boats)
        {
            var newMake = string.IsNullOrWhiteSpace(boat.Make)
                ? boat.Make
                : BoatDataNormalizer.NormalizeMake(boat.Make);
            var newModel = string.IsNullOrWhiteSpace(boat.Model)
                ? boat.Model
                : BoatDataNormalizer.NormalizeModel(boat.Model);

            if (newMake != boat.Make || newModel != boat.Model)
            {
                stats.BoatsUpdated++;
            }
        }
        stats.BoatsScanned = boats.Count;

        return stats;
    }

    public class NormalizationStats
    {
        public bool DryRun { get; set; }
        public int ListingsScanned { get; set; }
        public int ListingsUpdated { get; set; }
        public int BoatsScanned { get; set; }
        public int BoatsUpdated { get; set; }
    }
}
