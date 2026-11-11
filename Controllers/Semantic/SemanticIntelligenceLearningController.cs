using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Infrastructure.Authorization;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Semantic;

/// <summary>
/// Adaptive-learning surface — rules, performance, events, scraper profiles,
/// optimization, plus the recommendations / insights / outcomes /
/// timeseries that drive the admin <c>/admin/adaptive-learning</c> dashboard.
/// URLs preserved byte-for-byte under <c>/api/semanticintelligence</c>.
///
/// Unlike the other semantic-intelligence siblings, this controller does
/// not inject any <c>IHubContext&lt;&gt;</c>: all real-time broadcasts go
/// through <c>ISemanticBroadcaster</c> (injected per-method via
/// <c>[FromServices]</c>), which is already the stream-consumer-aligned
/// path. T-0686 does not need to touch any call site in this file.
///
/// S15 / FIND-001: the whole surface is admin-only (reads included — rule
/// definitions, learning statistics and scraper profiles are operator data).
/// Actions that also accept the Python service name their schemes per method;
/// the API-key principal carries the Admin role, so it satisfies this gate.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class SemanticIntelligenceLearningController : ApiControllerBase
{
    private readonly ISemanticLearningRulesManager _learningRules;
    private readonly ISemanticLearningPerformanceManager _learningPerformance;
    private readonly IAdaptiveLearningConfigurationManager _learningConfig;
    private readonly IMarketIntelligenceManager _marketIntelligence;
    private readonly IAdaptiveLearningOptimizer _optimizer;
    private readonly ILogger<SemanticIntelligenceLearningController> _logger;

    public SemanticIntelligenceLearningController(
        ISemanticLearningRulesManager learningRules,
        ISemanticLearningPerformanceManager learningPerformance,
        IAdaptiveLearningConfigurationManager learningConfig,
        IMarketIntelligenceManager marketIntelligence,
        IAdaptiveLearningOptimizer optimizer,
        ILogger<SemanticIntelligenceLearningController> logger)
    {
        _learningRules = learningRules;
        _learningPerformance = learningPerformance;
        _learningConfig = learningConfig;
        _marketIntelligence = marketIntelligence;
        _optimizer = optimizer;
        _logger = logger;
    }

    [HttpGet("adaptive-learning/rules/{scraperId}")]
    public async Task<ActionResult<ApiResponse<PagedResult<AdaptiveLearningRuleDto>>>> GetActiveLearningRules(
        int scraperId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _learningRules.GetActiveLearningRulesForScraperAsync(scraperId, cancellationToken);
            return Ok(ApiResponse<PagedResult<AdaptiveLearningRuleDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active learning rules");
            return StatusCode(500, ApiResponse<PagedResult<AdaptiveLearningRuleDto>>.InternalError("An internal error occurred."));
        }
    }

    // POST adaptive-learning/apply-rule/{ruleId} was removed.
    // Rules are applied by the Python extraction pipeline (
    // scraper_service/extraction/adaptive_learner.py) and emit
    // rule_applied envelopes; manual HTTP "apply" was misleading because
    // it never actually mutated extraction behavior.

    [HttpGet("adaptive-learning/evaluate-rule/{ruleId}")]
    public async Task<ActionResult<ApiResponse<LearningRuleEvaluation>>> EvaluateLearningRulePerformance(int ruleId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _learningRules.EvaluateLearningRulePerformanceAsync(ruleId, cancellationToken);
            return Ok(ApiResponse<LearningRuleEvaluation>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error evaluating learning rule performance");
            return StatusCode(500, ApiResponse<LearningRuleEvaluation>.InternalError("An internal error occurred."));
        }
    }

    // POST adaptive-learning/optimize/{scraperId} was removed.
    // The canonical optimize endpoint is `learning/scrapers/{scraperId}/optimize`
    // below, which calls IAdaptiveLearningOptimizer directly. The manager-level
    // shim it used to call has also been removed.

    [HttpGet("learning/statistics")]
    public async Task<ActionResult<ApiResponse<LearningSystemStatisticsDto>>> GetLearningStatistics(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting learning system statistics");

            var result = await _marketIntelligence.GetLearningSystemStatisticsAsync(fromDate, toDate, cancellationToken);

            return Ok(ApiResponse<LearningSystemStatisticsDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting learning statistics");
            return StatusCode(500, ApiResponse<LearningSystemStatisticsDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/configuration")]
    public async Task<ActionResult<ApiResponse<AdaptiveLearningConfigurationDto>>> GetAdaptiveLearningConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting adaptive learning configuration");

            var config = await _learningConfig.GetAdaptiveLearningConfigurationAsync(cancellationToken);

            return Ok(ApiResponse<AdaptiveLearningConfigurationDto>.Ok(config));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting adaptive learning configuration");
            return StatusCode(500, ApiResponse<AdaptiveLearningConfigurationDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpPut("learning/configuration")]
    public async Task<ActionResult<ApiResponse<AdaptiveLearningConfigurationDto>>> UpdateAdaptiveLearningConfiguration(
        [FromBody] AdaptiveLearningConfigurationDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Updating adaptive learning configuration");

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var resultDto = await _learningConfig.UpdateAdaptiveLearningConfigurationAsync(dto, userId, cancellationToken);

            return Ok(ApiResponse<AdaptiveLearningConfigurationDto>.Ok(resultDto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating adaptive learning configuration");
            return StatusCode(500, ApiResponse<AdaptiveLearningConfigurationDto>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Lightweight runtime-config endpoint for Python. Returns only the
    /// knobs Python actually needs at hot-path time so the JSON stays small
    /// and the call cheap to poll. Authenticated via API key only — Python
    /// hits this; the admin UI uses GET /learning/configuration for the
    /// full DTO.
    /// </summary>
    [HttpGet("learning/configuration/runtime")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ApiResponse<object>>> GetAdaptiveLearningRuntimeConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _learningConfig.GetAdaptiveLearningConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<object>.Ok(new
            {
                ruleCacheTtlMinutes = config.RuleCacheTtlMinutes,
                optimizerWindowDays = config.OptimizerWindowDays,
                orphanRuleArchiveDays = config.OrphanRuleArchiveDays,
                autoOptimization = config.AutoOptimization,
                feedbackIncorporation = config.FeedbackIncorporation,
                experimentalFeatures = config.ExperimentalFeatures,
                updatedAt = config.UpdatedAt,
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting adaptive learning runtime configuration");
            return StatusCode(500, new { Error = "An internal error occurred." });
        }
    }

    /// <summary>
    /// Active-rule query used by Python's <c>LearnedRulesService</c> on cold-
    /// start hydration. Filter by domain / scraperId / fieldName so Python
    /// pulls only the rules it'll actually apply for the page it's working.
    /// Dual-scheme: admin UI may also call this when filtering the Rules tab.
    /// </summary>
    [HttpGet("learning/rules/active")]
    [Authorize(AuthenticationSchemes = "Bearer," + PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ApiResponse<ActiveRulesQueryResponse>>> GetActiveLearningRulesQuery(
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromQuery] string? domain = null,
        [FromQuery] int? scraperId = null,
        [FromQuery] string? fieldName = null,
        [FromQuery] int limit = 500,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 2000);
            var q = context.AdaptiveLearningRules
                .AsNoTracking()
                .Where(r => r.IsActive);
            if (!string.IsNullOrEmpty(domain))
            {
                q = q.Where(r => r.Domain == domain || r.Domain == null);
            }
            if (scraperId.HasValue)
            {
                // ScraperId == 0 means "domain-wide" — applies to every scraper
                // on the domain (used by the spec-coverage analyzer and by
                // rejection-feedback proposals that carry no per-scraper signal).
                // Serve those alongside the requesting scraper's own rules.
                var sid = scraperId.Value;
                q = q.Where(r => r.ScraperId == sid || r.ScraperId == 0);
            }
            if (!string.IsNullOrEmpty(fieldName))
            {
                q = q.Where(r => r.FieldName == fieldName || r.FieldName == null);
            }
            var rules = await q
                .OrderByDescending(r => r.Priority)
                .ThenByDescending(r => r.ConfidenceScore)
                .Take(limit)
                .Select(r => new
                {
                    id = r.Id,
                    ruleId = r.RuleId,
                    ruleName = r.RuleName,
                    ruleType = r.RuleType,
                    ruleCategory = r.RuleCategory,
                    scraperId = r.ScraperId,
                    domain = r.Domain,
                    fieldName = r.FieldName,
                    priority = r.Priority,
                    confidenceScore = r.ConfidenceScore,
                    impactScore = r.ImpactScore,
                    conditionsJson = r.ConditionsJson,
                    actionsJson = r.ActionsJson,
                    ruleVersion = r.RuleVersion,
                    updatedAt = r.UpdatedAt,
                })
                .ToListAsync(cancellationToken);
            return Ok(ApiResponse<ActiveRulesQueryResponse>.Ok(new ActiveRulesQueryResponse(rules.Cast<object>().ToList(), rules.Count, DateTime.UtcNow)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active learning rules query");
            return StatusCode(500, ApiResponse<ActiveRulesQueryResponse>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("learning/configuration/reset")]
    public async Task<ActionResult<ApiResponse<AdaptiveLearningConfigurationDto>>> ResetAdaptiveLearningConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Resetting adaptive learning configuration to defaults");

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var resultDto = await _learningConfig.ResetAdaptiveLearningConfigurationAsync(userId, cancellationToken);

            return Ok(ApiResponse<AdaptiveLearningConfigurationDto>.Ok(resultDto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting adaptive learning configuration");
            return StatusCode(500, ApiResponse<AdaptiveLearningConfigurationDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/rules/performance")]
    // Dual-scheme: Python worker calls this with X-API-Key to hydrate its
    // adaptive-learning store on boot; the /admin/adaptive-learning page
    // calls it as a logged-in admin via JWT. Accept either.
    [Authorize(AuthenticationSchemes = "Bearer," + PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ApiResponse<PagedResult<RulePerformanceDto>>>> GetAllRulesPerformance(
        [FromQuery] int? scraperId = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting performance metrics for all learning rules");

            var result = await _learningPerformance.GetAllLearningRulesPerformanceAsync(scraperId, fromDate, toDate, cancellationToken);

            return Ok(ApiResponse<PagedResult<RulePerformanceDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all rules performance");
            return StatusCode(500, ApiResponse<PagedResult<RulePerformanceDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/rules/{ruleId}/performance")]
    public async Task<ActionResult<ApiResponse<RulePerformanceDto>>> GetRulePerformance(
        int ruleId,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting performance metrics for rule {RuleId}", ruleId);

            var result = await _learningPerformance.GetLearningRulePerformanceAsync(ruleId, fromDate, toDate, cancellationToken);

            if (result == null)
            {
                return NotFound(ApiResponse<RulePerformanceDto>.NotFound($"Learning rule {ruleId} not found"));
            }

            return Ok(ApiResponse<RulePerformanceDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting rule performance");
            return StatusCode(500, ApiResponse<RulePerformanceDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/events")]
    // Dual-scheme: Python worker hydrates from this with X-API-Key on boot;
    // the /admin/adaptive-learning page calls it as a JWT-authenticated
    // admin. Accept either.
    [Authorize(AuthenticationSchemes = "Bearer," + PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ApiResponse<PagedResult<LearningEventDto>>>> GetLearningEvents(
        [FromQuery] int? scraperId = null,
        [FromQuery] string? eventType = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int limit = 100,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting learning events");

            limit = Math.Clamp(limit, 1, 1000);
            var result = await _learningPerformance.GetLearningEventsAsync(scraperId, eventType, fromDate, toDate, limit, cancellationToken);

            return Ok(ApiResponse<PagedResult<LearningEventDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting learning events");
            return StatusCode(500, ApiResponse<PagedResult<LearningEventDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/scrapers/profiles")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperLearningProfileDto>>>> GetScraperLearningProfiles(
        [FromQuery] int? scraperId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting scraper learning profiles");

            var result = await _learningPerformance.GetScraperLearningProfilesAsync(scraperId, cancellationToken);

            return Ok(ApiResponse<PagedResult<ScraperLearningProfileDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper learning profiles");
            return StatusCode(500, ApiResponse<PagedResult<ScraperLearningProfileDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/scrapers/{scraperId}/rules")]
    public async Task<ActionResult<ApiResponse<PagedResult<AdaptiveLearningRuleDto>>>> GetScraperLearningRules(
        int scraperId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting learning rules for scraper {ScraperId}", scraperId);

            var result = await _learningRules.GetActiveLearningRulesForScraperAsync(scraperId, cancellationToken);

            return Ok(ApiResponse<PagedResult<AdaptiveLearningRuleDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper learning rules");
            return StatusCode(500, ApiResponse<PagedResult<AdaptiveLearningRuleDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("learning/scrapers/{scraperId}/optimize")]
    public async Task<ActionResult<ApiResponse<ScraperOptimizationResultDto>>> OptimizeScraperLearning(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Optimizing learning for scraper {ScraperId}", scraperId);

            // Manual trigger — bypasses the AutoOptimization gate. The optimizer
            // broadcasts started/progress/finished events itself; we don't need
            // to re-broadcast here.
            var summary = await _optimizer.OptimizeAsync(scraperId, cancellationToken);

            return Ok(ApiResponse<ScraperOptimizationResultDto>.Ok(new ScraperOptimizationResultDto
            {
                Success = true,
                ScraperId = scraperId,
                OptimizedAt = summary.FinishedAt,
                Message = summary.ChangesMade > 0
                    ? $"Optimization completed: {summary.ChangesMade} changes across {summary.RulesEvaluated} rules"
                    : $"Optimization completed: no changes needed across {summary.RulesEvaluated} rules",
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error optimizing scraper learning");
            return StatusCode(500, ApiResponse<ScraperOptimizationResultDto>.InternalError("An internal error occurred."));
        }
    }

    // POST learning/rules/{ruleId}/apply was removed.
    // See note above: extraction pipeline owns rule application.

    // ── Rule detail + lifecycle (drives the /rules/[id] page) ──────────

    [HttpGet("learning/rules/{ruleId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> GetRuleDetail(
        int ruleId,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        CancellationToken cancellationToken = default)
    {
        var rule = await context.AdaptiveLearningRules
            .AsNoTracking()
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == ruleId, cancellationToken);
        if (rule is null) return NotFound(ApiResponse<object>.NotFound($"Rule {ruleId} not found"));

        var apps = await context.Set<SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleApplication>()
            .AsNoTracking()
            .Where(a => a.RuleId == ruleId)
            .OrderByDescending(a => a.AppliedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var domainBreakdown = apps
            .Where(a => !string.IsNullOrEmpty(a.Domain))
            .GroupBy(a => a.Domain!)
            .Select(g => new
            {
                domain = g.Key,
                total = g.Count(),
                succeeded = g.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Succeeded),
                failed = g.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed),
                skipped = g.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Skipped),
            })
            .OrderByDescending(x => x.total)
            .ToList();

        return Ok(ApiResponse<object>.Ok(new
        {
            id = rule.Id,
            ruleId = rule.RuleId,
            ruleName = rule.RuleName,
            ruleDescription = rule.RuleDescription,
            ruleType = rule.RuleType,
            ruleCategory = rule.RuleCategory,
            scraperId = rule.ScraperId,
            scraperName = rule.ScraperConfiguration?.Name,
            domain = rule.Domain,
            fieldName = rule.FieldName,
            priority = rule.Priority,
            confidenceScore = rule.ConfidenceScore,
            impactScore = rule.ImpactScore,
            performanceScore = rule.PerformanceScore,
            applicationCount = rule.ApplicationCount,
            successCount = rule.SuccessCount,
            isActive = rule.IsActive,
            ruleVersion = rule.RuleVersion,
            deactivatedAt = rule.DeactivatedAt,
            deactivationReason = rule.DeactivationReason,
            deactivationCategory = rule.DeactivationCategory?.ToString(),
            lastAppliedAt = rule.LastAppliedAt,
            createdAt = rule.CreatedAt,
            updatedAt = rule.UpdatedAt,
            conditionsJson = rule.ConditionsJson,
            actionsJson = rule.ActionsJson,
            metadataJson = rule.MetadataJson,
            applications = apps.Select(a => new
            {
                id = a.Id,
                appliedAt = a.AppliedAt,
                outcome = a.Outcome.ToString(),
                domain = a.Domain,
                extractedFieldName = a.ExtractedFieldName,
                beforeValue = a.BeforeValue,
                afterValue = a.AfterValue,
                failureReason = a.FailureReason,
                durationMs = a.DurationMs,
                scraperRunId = a.ScraperRunId,
                boatListingId = a.BoatListingId,
            }).ToList(),
            domainBreakdown,
        }));
    }

    public sealed class DeactivateRuleRequest
    {
        public string? Reason { get; set; }
        /// <summary>
        /// LearningRuleDeactivationCategory enum value as string (Manual,
        /// PoorPerformance, Superseded, Obsolete, OrphanedScraper). Null
        /// defaults to Manual.
        /// </summary>
        public string? Category { get; set; }
    }

    private static SailNexus.Models.Enums.LearningRuleDeactivationCategory ParseDeactivationCategory(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Models.Enums.LearningRuleDeactivationCategory.Manual;
        return Enum.TryParse<Models.Enums.LearningRuleDeactivationCategory>(raw, ignoreCase: true, out var parsed)
            ? parsed
            : Models.Enums.LearningRuleDeactivationCategory.Manual;
    }

    [HttpPost("learning/rules/{ruleId:int}/deactivate")]
    public async Task<ActionResult<ApiResponse<RuleDeactivatedResponse>>> DeactivateRule(
        int ruleId,
        [FromBody] DeactivateRuleRequest body,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        var rule = await context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.Id == ruleId, cancellationToken);
        if (rule is null) return NotFound(ApiResponse<RuleDeactivatedResponse>.NotFound($"Rule {ruleId} not found"));
        if (!rule.IsActive) return Ok(ApiResponse<RuleStatusResponse>.Ok(new RuleStatusResponse(true, "Already inactive")));

        var reason = string.IsNullOrWhiteSpace(body?.Reason)
            ? "Manually deactivated by admin"
            : body!.Reason!;

        rule.IsActive = false;
        rule.DeactivatedAt = DateTime.UtcNow;
        rule.DeactivationReason = reason.Length > 500 ? reason[..500] : reason;
        rule.DeactivationCategory = ParseDeactivationCategory(body?.Category);
        rule.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        await broadcaster.BroadcastLearningRuleDeactivatedAsync(rule.Id, reason, cancellationToken);
        return Ok(ApiResponse<RuleDeactivatedResponse>.Ok(new RuleDeactivatedResponse(rule.Id, rule.DeactivatedAt, rule.DeactivationCategory?.ToString())));
    }

    [HttpPost("learning/rules/{ruleId:int}/activate")]
    public async Task<ActionResult<ApiResponse<RuleActivatedResponse>>> ActivateRule(
        int ruleId,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        var rule = await context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.Id == ruleId, cancellationToken);
        if (rule is null) return NotFound(ApiResponse<RuleActivatedResponse>.NotFound($"Rule {ruleId} not found"));
        if (rule.IsActive) return Ok(ApiResponse<RuleStatusResponse>.Ok(new RuleStatusResponse(true, "Already active")));

        rule.IsActive = true;
        rule.DeactivatedAt = null;
        rule.DeactivationReason = null;
        rule.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        await broadcaster.BroadcastLearningRuleUpdatedAsync(new
        {
            id = rule.Id,
            ruleId = rule.RuleId,
            ruleName = rule.RuleName,
            isActive = true,
        }, cancellationToken);
        return Ok(ApiResponse<RuleActivatedResponse>.Ok(new RuleActivatedResponse(rule.Id)));
    }

    [HttpDelete("learning/rules/{ruleId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteRule(
        int ruleId,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        var rule = await context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.Id == ruleId, cancellationToken);
        if (rule is null) return NotFound(ApiResponse<object>.NotFound($"Rule {ruleId} not found"));

        context.AdaptiveLearningRules.Remove(rule);
        await context.SaveChangesAsync(cancellationToken);

        await broadcaster.BroadcastLearningRuleDeactivatedAsync(rule.Id, "Deleted by admin", cancellationToken);
        return NoContent();
    }

    public sealed class BulkRulesRequest
    {
        public List<int> RuleIds { get; set; } = new();
        public string? Reason { get; set; }
        /// <summary>
        /// Category for bulk-deactivate; ignored by bulk-activate. See
        /// LearningRuleDeactivationCategory; null defaults to Manual.
        /// </summary>
        public string? Category { get; set; }
    }

    [HttpPost("learning/rules/bulk-deactivate")]
    public async Task<ActionResult<ApiResponse<BulkDeactivatedResponse>>> BulkDeactivate(
        [FromBody] BulkRulesRequest body,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        if (body.RuleIds.Count == 0) return BadRequest(ApiResponse<BulkDeactivatedResponse>.ValidationError("ruleIds required"));
        var ids = body.RuleIds.Distinct().ToList();
        var rules = await context.AdaptiveLearningRules
            .Where(r => ids.Contains(r.Id) && r.IsActive)
            .ToListAsync(cancellationToken);
        var reason = string.IsNullOrWhiteSpace(body.Reason) ? "Bulk deactivation by admin" : body.Reason!;
        var category = ParseDeactivationCategory(body.Category);
        foreach (var rule in rules)
        {
            rule.IsActive = false;
            rule.DeactivatedAt = DateTime.UtcNow;
            rule.DeactivationReason = reason.Length > 500 ? reason[..500] : reason;
            rule.DeactivationCategory = category;
            rule.UpdatedAt = DateTime.UtcNow;
        }
        await context.SaveChangesAsync(cancellationToken);
        foreach (var rule in rules)
            await broadcaster.BroadcastLearningRuleDeactivatedAsync(rule.Id, reason, cancellationToken);
        return Ok(ApiResponse<BulkDeactivatedResponse>.Ok(new BulkDeactivatedResponse(rules.Count, category.ToString())));
    }

    [HttpPost("learning/rules/bulk-activate")]
    public async Task<ActionResult<ApiResponse<BulkActivatedResponse>>> BulkActivate(
        [FromBody] BulkRulesRequest body,
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        if (body.RuleIds.Count == 0) return BadRequest(ApiResponse<BulkActivatedResponse>.ValidationError("ruleIds required"));
        var ids = body.RuleIds.Distinct().ToList();
        var rules = await context.AdaptiveLearningRules
            .Where(r => ids.Contains(r.Id) && !r.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var rule in rules)
        {
            rule.IsActive = true;
            rule.DeactivatedAt = null;
            rule.DeactivationReason = null;
            rule.UpdatedAt = DateTime.UtcNow;
        }
        await context.SaveChangesAsync(cancellationToken);
        foreach (var rule in rules)
            await broadcaster.BroadcastLearningRuleUpdatedAsync(new { id = rule.Id, ruleId = rule.RuleId, isActive = true }, cancellationToken);
        return Ok(ApiResponse<BulkActivatedResponse>.Ok(new BulkActivatedResponse(rules.Count)));
    }

    // ── Recommendations accept / dismiss ───────────────────────────────

    public sealed class AcceptRecommendationRequest
    {
        public string? Notes { get; set; }
        /// <summary>Pass-through from the recommendation card — drives outcome measurement.</summary>
        public string? MetricKey { get; set; }
        /// <summary>Scope for the metric sample (matches card's ScraperIds[0] if any).</summary>
        public int? ScraperId { get; set; }
        public string? Domain { get; set; }
    }

    private (string userId, string? email) ResolvePrincipal()
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? User.Identity?.Name
                     ?? string.Empty;
        var email = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                    ?? User.Identity?.Name;
        return (userId, email);
    }

    private static Models.Enums.LearningInsightDismissalCategory ParseDismissalCategory(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Models.Enums.LearningInsightDismissalCategory.Unspecified;
        return Enum.TryParse<Models.Enums.LearningInsightDismissalCategory>(raw, ignoreCase: true, out var parsed)
            ? parsed
            : Models.Enums.LearningInsightDismissalCategory.Unspecified;
    }

    public sealed class DismissRecommendationRequest
    {
        public string? Reason { get; set; }
        public string? Category { get; set; }   // LearningInsightDismissalCategory string
    }

    [HttpPost("learning/recommendations/{recId}/accept")]
    public async Task<ActionResult<ApiResponse<AcceptRecommendationResponse>>> AcceptRecommendation(
        string recId,
        [FromBody] AcceptRecommendationRequest body,
        [FromServices] ILearningRulePublisher publisher,
        [FromServices] IAdaptiveLearningInsightDismissalRepository dismissals,
        [FromServices] Services.AdaptiveLearning.Outcomes.IRecommendationOutcomeService outcomes,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        // 1. Publish rule_proposed envelope (existing behavior — drives the
        //    optimizer to materialize a real rule).
        var payload = new LearningRuleProposedPayload
        {
            ScraperId = 0,
            Domain = "recommendation_engine",
            FieldName = null,
            RuleName = $"admin_accepted::{recId}",
            RuleDescription = body?.Notes ?? "Recommendation accepted by admin",
            RuleType = "recommendation_tuning",
            RuleCategory = "recommendation",
            SourceRuleId = $"admin:accepted:{recId}",
            Priority = 75,
            ConfidenceScore = 0.9m,
            ImpactScore = 0.7m,
            Metadata = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                acceptedAt = DateTime.UtcNow,
                acceptedBy = User.Identity?.Name,
                originalRecommendationId = recId,
                notes = body?.Notes,
            }),
        };
        var msgId = await publisher.PublishRuleProposedAsync(payload, cancellationToken);

        // 2. Persist the dismissal-style suppression so the card stops surfacing
        //    on this admin's board (permanent — Accepted is not auto-expired).
        var (userId, email) = ResolvePrincipal();
        await dismissals.RecordAsync(
            insightId: recId,
            kind: Models.Enums.LearningInsightKind.Recommendation,
            action: Models.Enums.LearningInsightAction.Accepted,
            aspNetUserId: userId,
            email: email,
            category: Models.Enums.LearningInsightDismissalCategory.Unspecified,
            notes: body?.Notes,
            relatedRuleId: null,
            expiresAt: null,
            cancellationToken: cancellationToken);

        // 3. Record outcome baseline — captures the metric value at accept-time
        //    so the measurement job can resolve "did this work?" in 7 days.
        //    metricKey + scope come in via the request when the provider declared them.
        if (!string.IsNullOrEmpty(body?.MetricKey))
        {
            await outcomes.RecordBaselineAsync(
                insightId: recId,
                kind: Models.Enums.LearningInsightKind.Recommendation,
                action: Models.Enums.LearningInsightAction.Accepted,
                metricKey: body.MetricKey,
                aspNetUserId: userId,
                scraperId: body.ScraperId,
                domain: body.Domain,
                relatedRuleId: null,
                cancellationToken: cancellationToken);
        }

        // 4. Broadcast so other admin sessions refresh.
        await broadcaster.BroadcastRecommendationsChangedAsync($"accepted:{recId}", cancellationToken);

        return Ok(ApiResponse<AcceptRecommendationResponse>.Ok(new AcceptRecommendationResponse(recId, msgId)));
    }

    [HttpPost("learning/recommendations/{recId}/dismiss")]
    public async Task<ActionResult<ApiResponse<DismissRecommendationResponse>>> DismissRecommendation(
        string recId,
        [FromBody] DismissRecommendationRequest? body,
        [FromServices] IAdaptiveLearningInsightDismissalRepository dismissals,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Admin {User} dismissed recommendation {RecId} at {When:O}",
            User.Identity?.Name, recId, DateTime.UtcNow);

        var (userId, email) = ResolvePrincipal();
        var config = await _learningConfig.GetAdaptiveLearningConfigurationAsync(cancellationToken);
        var category = ParseDismissalCategory(body?.Category);
        var ttlDays = Math.Max(1, config.DismissalTtlDays);
        var expiresAt = DateTime.UtcNow.AddDays(ttlDays);

        await dismissals.RecordAsync(
            insightId: recId,
            kind: Models.Enums.LearningInsightKind.Recommendation,
            action: Models.Enums.LearningInsightAction.Dismissed,
            aspNetUserId: userId,
            email: email,
            category: category,
            notes: body?.Reason,
            relatedRuleId: null,
            expiresAt: expiresAt,
            cancellationToken: cancellationToken);

        await broadcaster.BroadcastRecommendationsChangedAsync($"dismissed:{recId}", cancellationToken);

        return Ok(ApiResponse<DismissRecommendationResponse>.Ok(new DismissRecommendationResponse(recId, DateTime.UtcNow, expiresAt)));
    }

    [HttpPost("learning/insights/{insightId}/dismiss")]
    public async Task<ActionResult<ApiResponse<DismissInsightResponse>>> DismissInsight(
        string insightId,
        [FromBody] DismissRecommendationRequest? body,
        [FromServices] IAdaptiveLearningInsightDismissalRepository dismissals,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        var (userId, email) = ResolvePrincipal();
        var config = await _learningConfig.GetAdaptiveLearningConfigurationAsync(cancellationToken);
        var category = ParseDismissalCategory(body?.Category);
        var ttlDays = Math.Max(1, config.DismissalTtlDays);
        var expiresAt = DateTime.UtcNow.AddDays(ttlDays);

        await dismissals.RecordAsync(
            insightId: insightId,
            kind: Models.Enums.LearningInsightKind.Insight,
            action: Models.Enums.LearningInsightAction.Dismissed,
            aspNetUserId: userId,
            email: email,
            category: category,
            notes: body?.Reason,
            relatedRuleId: null,
            expiresAt: expiresAt,
            cancellationToken: cancellationToken);

        await broadcaster.BroadcastInsightsChangedAsync($"dismissed:{insightId}", cancellationToken);

        return Ok(ApiResponse<DismissInsightResponse>.Ok(new DismissInsightResponse(insightId, DateTime.UtcNow, expiresAt)));
    }

    // ── Create rule from insight ───────────────────────────────────────

    public sealed class CreateRuleFromInsightRequest
    {
        public required string InsightId { get; set; }
        public required string RuleName { get; set; }
        public string? RuleDescription { get; set; }
        public required string RuleType { get; set; }
        public string? RuleCategory { get; set; }
        public int? ScraperId { get; set; }
        public string? Domain { get; set; }
        public string? FieldName { get; set; }
        public int Priority { get; set; } = 50;
        public decimal ConfidenceScore { get; set; } = 0.7m;
        public decimal ImpactScore { get; set; } = 0.5m;
        public System.Text.Json.JsonElement? Conditions { get; set; }
        public System.Text.Json.JsonElement? Actions { get; set; }
        /// <summary>Optional — pass-through for outcome measurement.</summary>
        public string? MetricKey { get; set; }
    }

    [HttpPost("learning/insights/{insightId}/create-rule")]
    public async Task<ActionResult<ApiResponse<CreateRuleFromInsightResponse>>> CreateRuleFromInsight(
        string insightId,
        [FromBody] CreateRuleFromInsightRequest body,
        [FromServices] ILearningRulePublisher publisher,
        [FromServices] IAdaptiveLearningInsightDismissalRepository dismissals,
        [FromServices] Services.AdaptiveLearning.Outcomes.IRecommendationOutcomeService outcomes,
        [FromServices] ISemanticBroadcaster broadcaster,
        CancellationToken cancellationToken = default)
    {
        if (body.InsightId != insightId)
            return BadRequest(ApiResponse<CreateRuleFromInsightResponse>.ValidationError("insightId mismatch"));

        var payload = new LearningRuleProposedPayload
        {
            ScraperId = body.ScraperId ?? 0,
            Domain = body.Domain,
            FieldName = body.FieldName,
            RuleName = body.RuleName,
            RuleDescription = body.RuleDescription,
            RuleType = body.RuleType,
            RuleCategory = body.RuleCategory ?? "extraction",
            SourceRuleId = $"insight:{insightId}",
            Conditions = body.Conditions,
            Actions = body.Actions,
            Priority = body.Priority,
            ConfidenceScore = body.ConfidenceScore,
            ImpactScore = body.ImpactScore,
            Metadata = System.Text.Json.JsonSerializer.SerializeToElement(new
            {
                createdFromInsightId = insightId,
                createdBy = User.Identity?.Name,
                createdAt = DateTime.UtcNow,
            }),
        };
        var msgId = await publisher.PublishRuleProposedAsync(payload, cancellationToken);

        // Suppress the insight from this admin's board (permanent — the
        // insight has been actioned).
        var (userId, email) = ResolvePrincipal();
        await dismissals.RecordAsync(
            insightId: insightId,
            kind: Models.Enums.LearningInsightKind.Insight,
            action: Models.Enums.LearningInsightAction.CreatedRule,
            aspNetUserId: userId,
            email: email,
            category: Models.Enums.LearningInsightDismissalCategory.Unspecified,
            notes: body.RuleDescription,
            relatedRuleId: null,
            expiresAt: null,
            cancellationToken: cancellationToken);

        // Outcome baseline — measure "unlearned_pattern_count" for the
        // affected domain so we can see if the new rule actually drained
        // the pattern backlog. Best-fit default; providers that want a
        // different metric can supply it explicitly later.
        if (!string.IsNullOrEmpty(body.MetricKey))
        {
            await outcomes.RecordBaselineAsync(
                insightId: insightId,
                kind: Models.Enums.LearningInsightKind.Insight,
                action: Models.Enums.LearningInsightAction.CreatedRule,
                metricKey: body.MetricKey,
                aspNetUserId: userId,
                scraperId: body.ScraperId,
                domain: body.Domain,
                relatedRuleId: null,
                cancellationToken: cancellationToken);
        }

        await broadcaster.BroadcastInsightsChangedAsync($"created-rule:{insightId}", cancellationToken);

        return Ok(ApiResponse<CreateRuleFromInsightResponse>.Ok(new CreateRuleFromInsightResponse(insightId, msgId)));
    }

    // ── Recommendations + Insights generation endpoints ────────────────

    [HttpGet("learning/recommendations")]
    public async Task<ActionResult<ApiResponse<List<LearningRecommendationCardDto>>>> GetRecommendations(
        [FromServices] IAdaptiveLearningRecommendationGenerator generator,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var (userId, _) = ResolvePrincipal();
            var cards = await generator.GenerateAsync(userId, cancellationToken);
            return Ok(ApiResponse<List<LearningRecommendationCardDto>>.Ok(cards));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating learning recommendations");
            return StatusCode(500, ApiResponse<List<LearningRecommendationCardDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/insights")]
    public async Task<ActionResult<ApiResponse<List<LearningInsightCardDto>>>> GetInsights(
        [FromServices] IAdaptiveLearningInsightGenerator generator,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var (userId, _) = ResolvePrincipal();
            var cards = await generator.GenerateAsync(userId, cancellationToken);
            return Ok(ApiResponse<List<LearningInsightCardDto>>.Ok(cards));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating learning insights");
            return StatusCode(500, ApiResponse<List<LearningInsightCardDto>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("learning/outcomes")]
    public async Task<ActionResult<ApiResponse<object>>> GetOutcomes(
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 200);
            var rows = await context.AdaptiveLearningRecommendationOutcomes
                .AsNoTracking()
                .OrderByDescending(o => o.AcceptedAt)
                .Take(limit)
                .Select(o => new
                {
                    id = o.Id,
                    insightId = o.InsightId,
                    kind = o.Kind.ToString(),
                    action = o.Action.ToString(),
                    metricKey = o.MetricKey,
                    scraperId = o.ScraperId,
                    domain = o.Domain,
                    relatedRuleId = o.RelatedRuleId,
                    acceptedAt = o.AcceptedAt,
                    measuredAt = o.MeasuredAt,
                    measurementWindowDays = o.MeasurementWindowDays,
                    beforeMetricValue = o.BeforeMetricValue,
                    afterMetricValue = o.AfterMetricValue,
                    improvementPct = o.ImprovementPct,
                    status = o.MeasuredAt == null ? "pending" : "measured",
                })
                .ToListAsync(cancellationToken);
            return Ok(ApiResponse<object>.Ok(rows));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendation outcomes");
            return StatusCode(500, ApiResponse<object>.InternalError("An internal error occurred."));
        }
    }

    // ── Time-series for the Performance tab charts ─────────────────────

    [HttpGet("learning/timeseries")]
    public async Task<ActionResult<ApiResponse<LearningMetricSeriesResponse>>> GetTimeseries(
        [FromQuery] string metric,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string bucket = "day",
        [FromServices] SailNexus.Data.SailboatNexusContext context = default!,
        CancellationToken cancellationToken = default)
    {
        var since = from ?? DateTime.UtcNow.AddDays(-30);
        var until = to ?? DateTime.UtcNow;
        var truncSql = bucket?.ToLowerInvariant() switch
        {
            "hour" => "HOUR",
            "week" => "WEEK",
            "month" => "MONTH",
            _ => "DAY",
        };
        if (string.IsNullOrWhiteSpace(metric)) return BadRequest(ApiResponse<LearningMetricSeriesResponse>.ValidationError("metric required"));

        switch (metric.ToLowerInvariant())
        {
            case "rule_success_rate":
            {
                var apps = await context.Set<SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleApplication>()
                    .AsNoTracking()
                    .Where(a => a.AppliedAt >= since && a.AppliedAt <= until)
                    .Select(a => new { a.AppliedAt, a.Outcome })
                    .ToListAsync(cancellationToken);

                var points = apps
                    .GroupBy(a => BucketStart(a.AppliedAt, truncSql))
                    .OrderBy(g => g.Key)
                    .Select(g => new
                    {
                        bucket = g.Key,
                        total = g.Count(),
                        successRate = g.Any()
                            ? g.Count(x => x.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Succeeded) / (double)g.Count()
                            : 0d,
                    })
                    .ToList();
                return Ok(ApiResponse<LearningMetricSeriesResponse>.Ok(new LearningMetricSeriesResponse(metric, truncSql, points.Cast<object>().ToList())));
            }

            case "rules_created":
            {
                var rows = await context.AdaptiveLearningRules
                    .AsNoTracking()
                    .Where(r => r.CreatedAt >= since && r.CreatedAt <= until)
                    .Select(r => new { r.CreatedAt })
                    .ToListAsync(cancellationToken);
                var points = rows
                    .GroupBy(r => BucketStart(r.CreatedAt, truncSql))
                    .OrderBy(g => g.Key)
                    .Select(g => new { bucket = g.Key, count = g.Count() })
                    .ToList();
                return Ok(ApiResponse<LearningMetricSeriesResponse>.Ok(new LearningMetricSeriesResponse(metric, truncSql, points.Cast<object>().ToList())));
            }

            case "rules_deactivated":
            {
                var rows = await context.AdaptiveLearningRules
                    .AsNoTracking()
                    .Where(r => r.DeactivatedAt != null && r.DeactivatedAt >= since && r.DeactivatedAt <= until)
                    .Select(r => new { DeactivatedAt = r.DeactivatedAt!.Value })
                    .ToListAsync(cancellationToken);
                var points = rows
                    .GroupBy(r => BucketStart(r.DeactivatedAt, truncSql))
                    .OrderBy(g => g.Key)
                    .Select(g => new { bucket = g.Key, count = g.Count() })
                    .ToList();
                return Ok(ApiResponse<LearningMetricSeriesResponse>.Ok(new LearningMetricSeriesResponse(metric, truncSql, points.Cast<object>().ToList())));
            }

            case "applications_volume":
            {
                var rows = await context.Set<SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleApplication>()
                    .AsNoTracking()
                    .Where(a => a.AppliedAt >= since && a.AppliedAt <= until)
                    .Select(a => new { a.AppliedAt, a.Outcome })
                    .ToListAsync(cancellationToken);
                var points = rows
                    .GroupBy(r => BucketStart(r.AppliedAt, truncSql))
                    .OrderBy(g => g.Key)
                    .Select(g => new
                    {
                        bucket = g.Key,
                        succeeded = g.Count(x => x.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Succeeded),
                        failed = g.Count(x => x.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed),
                        skipped = g.Count(x => x.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Skipped),
                    })
                    .ToList();
                return Ok(ApiResponse<LearningMetricSeriesResponse>.Ok(new LearningMetricSeriesResponse(metric, truncSql, points.Cast<object>().ToList())));
            }

            default:
                return BadRequest(ApiResponse<LearningMetricSeriesResponse>.ValidationError(
                    $"Unknown metric '{metric}'. Supported: rule_success_rate, rules_created, rules_deactivated, applications_volume"));
        }
    }

    private static DateTime BucketStart(DateTime when, string truncSql) => truncSql switch
    {
        "HOUR" => new DateTime(when.Year, when.Month, when.Day, when.Hour, 0, 0, DateTimeKind.Utc),
        "WEEK" => new DateTime(when.Year, when.Month, when.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(-(int)when.DayOfWeek),
        "MONTH" => new DateTime(when.Year, when.Month, 1, 0, 0, 0, DateTimeKind.Utc),
        _ => new DateTime(when.Year, when.Month, when.Day, 0, 0, 0, DateTimeKind.Utc),
    };

    /// <summary>
    /// Rejection-pattern insights for the admin Rejections tab. Replaces the
    /// deleted Python passthrough by joining AdaptiveLearningRule with
    /// AdaptiveLearningRuleApplication and rolling up counts per domain,
    /// failure reason, and recent adaptation.
    /// </summary>
    [HttpGet("learning/rejection-insights")]
    public async Task<ActionResult<ApiResponse<object>>> GetRejectionInsights(
        [FromServices] SailNexus.Data.SailboatNexusContext context,
        CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow.AddDays(-30);

        var apps = await context.Set<SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleApplication>()
            .AsNoTracking()
            .Where(a => a.AppliedAt >= since)
            .Select(a => new
            {
                a.RuleId,
                a.Domain,
                a.ExtractedFieldName,
                a.Outcome,
                a.AppliedAt,
                a.FailureReason,
            })
            .ToListAsync(cancellationToken);

        var totalRejectionsProcessed = apps.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed);

        var rejectionPatterns = apps
            .Where(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed && !string.IsNullOrEmpty(a.Domain))
            .GroupBy(a => a.Domain!)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(a => a.FailureReason ?? "unspecified")
                      .ToDictionary(x => x.Key, x => x.Count()));

        var domainAccuracyTrends = apps
            .Where(a => !string.IsNullOrEmpty(a.Domain))
            .GroupBy(a => a.Domain!)
            .ToDictionary(
                g => g.Key,
                g => g.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Succeeded) /
                     (double)Math.Max(1, g.Count()));

        var topFailureReasons = apps
            .Where(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed)
            .GroupBy(a => a.FailureReason ?? "unspecified")
            .Select(g => new { category = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .Take(10)
            .ToList();

        // Recent adaptations: rules created/updated in the last 7d
        var recentRules = await context.AdaptiveLearningRules
            .AsNoTracking()
            .Where(r => r.UpdatedAt >= DateTime.UtcNow.AddDays(-7))
            .OrderByDescending(r => r.UpdatedAt)
            .Take(20)
            .Select(r => new
            {
                domain = r.Domain ?? "*",
                category = r.RuleType ?? "general",
                patternCount = r.ApplicationCount,
                problematicFields = r.FieldName != null
                    ? new[] { r.FieldName }
                    : Array.Empty<string>(),
                recommendation = r.RuleDescription ?? r.RuleName,
                timestamp = r.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        int appsCount = apps.Count;
        int totalApps = Math.Max(1, appsCount);
        var learningMetrics = new Dictionary<string, double>
        {
            ["applications_30d"] = appsCount,
            ["failure_rate"] = apps.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Failed) / (double)totalApps,
            ["success_rate"] = apps.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Succeeded) / (double)totalApps,
            ["skip_rate"] = apps.Count(a => a.Outcome == SailNexus.Models.SemanticIntelligence.AdaptiveLearningRuleOutcome.Skipped) / (double)totalApps,
        };

        return Ok(ApiResponse<object>.Ok(new
        {
            totalRejectionsProcessed,
            rejectionPatterns,
            domainAccuracyTrends,
            topFailureReasons,
            recentAdaptations = recentRules,
            learningMetrics,
        }));
    }
}

public record ActiveRulesQueryResponse(List<object> Rules, int Count, DateTime RetrievedAt);
public record RuleStatusResponse(bool Ok, string Message);
public record RuleDeactivatedResponse(int RuleId, DateTime? DeactivatedAt, string? Category);
public record RuleActivatedResponse(int RuleId);
public record BulkDeactivatedResponse(int Deactivated, string Category);
public record BulkActivatedResponse(int Activated);
public record AcceptRecommendationResponse(string RecommendationId, string? StreamMessageId);
public record DismissRecommendationResponse(string RecommendationId, DateTime DismissedAt, DateTime ExpiresAt);
public record DismissInsightResponse(string InsightId, DateTime DismissedAt, DateTime ExpiresAt);
public record CreateRuleFromInsightResponse(string InsightId, string? StreamMessageId);
public record LearningMetricSeriesResponse(string Metric, string Bucket, List<object> Points);
