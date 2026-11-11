using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Python;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Analytics;
using SailNexus.Services.Idempotency;

namespace SailNexus.Controllers.Python;

/// <summary>
/// Strict Python -> .NET writeback endpoint for <see cref="SemanticAnalysisResult"/>
/// rows. All writes flow through this single controller and are validated against
/// <see cref="Validators.Python.SemanticAnalysisWriteRequestValidator"/>.
/// Wrapped in <see cref="IIdempotencyService"/> keyed on
/// (SegmentKey, SchemaVersion) so Python webhook retries — including those
/// triggered by transient .NET 5xx — never create duplicate analysis rows.
/// </summary>
[ApiController]
[Route("api/python-callback")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public class SemanticAnalysisCallbackController : ControllerBase
{
    /// <summary>
    /// How long a successful semantic-analysis writeback stays cached for
    /// idempotency dedup. Longer than any reasonable retry window from Python
    /// (which uses exponential backoff up to a few minutes) and short enough
    /// that the Redis key set doesn't grow unbounded.
    /// </summary>
    private static readonly TimeSpan IdempotencyTtl = TimeSpan.FromHours(1);

    private readonly SailboatNexusContext _db;
    private readonly IValidator<SemanticAnalysisWriteRequest> _validator;
    private readonly IIdempotencyService _idempotency;
    private readonly IAnalyticsCacheInvalidator? _analyticsCacheInvalidator;
    private readonly ILogger<SemanticAnalysisCallbackController> _logger;

    public SemanticAnalysisCallbackController(
        SailboatNexusContext db,
        IValidator<SemanticAnalysisWriteRequest> validator,
        IIdempotencyService idempotency,
        ILogger<SemanticAnalysisCallbackController> logger,
        IAnalyticsCacheInvalidator? analyticsCacheInvalidator = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _idempotency = idempotency ?? throw new ArgumentNullException(nameof(idempotency));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _analyticsCacheInvalidator = analyticsCacheInvalidator;
    }

    [HttpPost("semantic-analysis")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> WriteSemanticAnalysis(
        [FromBody] SemanticAnalysisWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(new { errors = new { Body = new[] { "Request body cannot be null." } } });
        }

        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());
            return BadRequest(new { errors });
        }

        var componentsCsv = string.Join(",", request.ComponentsUsed);
        if (componentsCsv.Length > 500)
        {
            componentsCsv = componentsCsv.Substring(0, 500);
        }

        var tagsCsv = string.Join(",", request.Tags ?? new List<string>());
        if (tagsCsv.Length > 500)
        {
            tagsCsv = tagsCsv.Substring(0, 500);
        }

        var resultData = JsonSerializer.Serialize(new
        {
            schemaVersion = request.SchemaVersion,
            validationStatus = "passed",
            segmentKey = request.SegmentKey,
            components = request.ComponentsUsed,
            tags = request.Tags ?? new List<string>()
        });

        // SegmentKey validator allows up to 200 chars; AnalysisId column caps at 100.
        var analysisId = request.SegmentKey.Length > 100
            ? request.SegmentKey.Substring(0, 100)
            : request.SegmentKey;

        var category = request.Category.Length > 50
            ? request.Category.Substring(0, 50)
            : request.Category;

        // Idempotency key folds in the segment + schema version so a Python
        // retry of the same writeback collapses to one row, but a legitimate
        // re-analysis of the same segment under a new schema produces a new row.
        var idempotencyKey = $"semantic-callback:{request.SegmentKey}:{request.SchemaVersion}";

        var idempotent = await _idempotency.RunOnceAsync(
            idempotencyKey,
            async ct =>
            {
                // DB-level filtered unique index on IdempotencyKey is the second
                // line of defense — if two pods race past the Redis lock somehow,
                // the unique constraint catches the duplicate.
                var existing = await _db.SemanticAnalysisResults
                    .AsNoTracking()
                    .Where(r => r.IdempotencyKey == idempotencyKey)
                    .Select(r => (int?)r.Id)
                    .FirstOrDefaultAsync(ct);
                if (existing.HasValue)
                {
                    return existing.Value;
                }

                var entity = new SemanticAnalysisResult
                {
                    AnalysisId = analysisId,
                    AnalysisType = SemanticAnalysisType.Comprehensive,
                    Category = category,
                    Tags = tagsCsv,
                    ConfidenceScore = request.ConfidenceScore,
                    ComponentsUsed = componentsCsv,
                    InsightsSummary = request.InsightsSummary.Length > 2000
                        ? request.InsightsSummary.Substring(0, 2000)
                        : request.InsightsSummary,
                    ResultData = resultData,
                    Success = request.Success,
                    CreatedAt = request.AnalyzedAt,
                    CreatedDate = request.AnalyzedAt,
                    SchemaVersion = request.SchemaVersion,
                    IdempotencyKey = idempotencyKey,
                };

                _db.SemanticAnalysisResults.Add(entity);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation(
                    "Persisted SemanticAnalysisResult {Id} from Python writeback (segment={Segment}, confidence={Confidence:F3})",
                    entity.Id, request.SegmentKey, request.ConfidenceScore);

                if (_analyticsCacheInvalidator != null)
                {
                    try
                    {
                        await _analyticsCacheInvalidator.InvalidateMarketWideAsync(ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to invalidate market-wide analytics cache after semantic writeback.");
                    }
                }

                return entity.Id;
            },
            IdempotencyTtl,
            cancellationToken);

        if (!idempotent.WasFirstRun)
        {
            _logger.LogInformation(
                "Idempotent replay swallowed for semantic writeback (segment={Segment}, schema={Schema}, existingId={Id})",
                request.SegmentKey, request.SchemaVersion, idempotent.Value);
        }

        return Created($"/api/python-callback/semantic-analysis/{idempotent.Value}", new { id = idempotent.Value });
    }
}
