using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Fixtures;
using SailNexus.Jobs;
using SailNexus.Models.Fixtures;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin read + manual-action API for fixtures promoted from approved
/// moderation. There is intentionally no Python → backend callback endpoint:
/// <see cref="FixturePromotionJob"/> reads everything it needs in-process
/// and interprets Python's HTTP response directly, so status updates never
/// leave the backend.
/// </summary>
[ApiController]
[Route("api/admin/promoted-fixtures")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class PromotedFixturesController : ControllerBase
{
    private readonly IPromotedFixtureRepository _repo;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<PromotedFixturesController> _logger;

    public PromotedFixturesController(
        IPromotedFixtureRepository repo,
        IBackgroundJobClient backgroundJobClient,
        ILogger<PromotedFixturesController> logger)
    {
        _repo = repo;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<PromotedFixtureDto>>>> GetPaged(
        [FromQuery] PromotedFixtureStatus? status = null,
        [FromQuery] string? site = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (items, total) = await _repo.GetPagedAsync(status, site, page, pageSize);
        return Ok(ApiResponse<PagedResult<PromotedFixtureDto>>.Ok(PagedResult<PromotedFixtureDto>.Create(
            items.Select(ToDto).ToList(),
            total,
            page,
            pageSize)));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PromotedFixtureDto>> GetById(int id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var row = await _repo.GetByIdAsync(id);
        return row is null ? NotFound() : Ok(ToDto(row));
    }

    [HttpPost("{id:int}/invalidate")]
    public async Task<IActionResult> ManuallyInvalidate(
        int id,
        [FromBody] ManualInvalidateRequest? request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var row = await _repo.GetByIdAsync(id);
        if (row is null) return NotFound();

        if (row.Status == PromotedFixtureStatus.Invalidated)
            return Ok(ApiResponse<InvalidationStatusResponse>.Ok(new InvalidationStatusResponse("already_invalidated", null)));

        var reason = string.IsNullOrWhiteSpace(request?.Reason) ? "manual_admin_action" : request!.Reason!;
        _backgroundJobClient.Enqueue<FixtureInvalidationJob>(
            job => job.RunAsync(id, reason));

        _logger.LogInformation("Admin manually invalidated promoted fixture {Id} (reason={Reason})", id, reason);
        return Accepted(new { status = "invalidation_enqueued", reason });
    }

    [HttpPost("{id:int}/retry")]
    public async Task<IActionResult> RetryFailed(int id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var row = await _repo.GetByIdAsync(id);
        if (row is null) return NotFound();

        if (row.Status != PromotedFixtureStatus.Failed && row.Status != PromotedFixtureStatus.Pending)
            return BadRequest(new { error = $"Cannot retry row in status {row.Status}" });

        _backgroundJobClient.Enqueue<FixturePromotionJob>(job => job.RunAsync(id));
        _logger.LogInformation("Admin retried promoted fixture {Id}", id);
        return Accepted(new { status = "retry_enqueued" });
    }

    private static PromotedFixtureDto ToDto(PromotedFixture row) => new()
    {
        Id = row.Id,
        BoatListingId = row.BoatListingId,
        ExtractionCaptureId = row.ExtractionCaptureId,
        ExtractionReviewId = row.ExtractionReviewId,
        Site = row.Site,
        FixtureName = row.FixtureName,
        SourceUrl = row.SourceUrl,
        Status = row.Status,
        HtmlSizeBytes = row.HtmlSizeBytes,
        PromotedAt = row.PromotedAt,
        PromotedByUserId = row.PromotedByUserId,
        InvalidatedAt = row.InvalidatedAt,
        InvalidationReason = row.InvalidationReason,
        LastCaptureError = row.LastCaptureError,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    public class ManualInvalidateRequest
    {
        public string? Reason { get; set; }
    }
}

public record InvalidationStatusResponse(string Status, string? Reason);
