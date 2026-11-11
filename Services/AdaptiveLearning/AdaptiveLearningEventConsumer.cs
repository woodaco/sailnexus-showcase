using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Persists scraper:learning_rules envelopes from Python into the .NET
/// adaptive-learning tables (AdaptiveLearningRule + AdaptiveLearningRuleApplication)
/// and fans the events out over SignalR via ISemanticBroadcaster.
///
/// The (SourceRuleId, RuleVersion) tuple is the cross-process identifier;
/// the .NET primary key Id is internal-only and not present in the Python
/// envelopes. RuleVersion bumps on every accepted conditions/actions edit.
/// </summary>
public sealed class AdaptiveLearningEventConsumer : IAdaptiveLearningEventConsumer
{
    private readonly SailboatNexusContext _context;
    private readonly ISemanticBroadcaster _broadcaster;
    private readonly ILogger<AdaptiveLearningEventConsumer> _logger;

    public AdaptiveLearningEventConsumer(
        SailboatNexusContext context,
        ISemanticBroadcaster broadcaster,
        ILogger<AdaptiveLearningEventConsumer> logger)
    {
        _context = context;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task HandleRuleProposedAsync(
        StreamEnvelope<LearningRuleProposedPayload> envelope,
        CancellationToken cancellationToken = default)
    {
        var p = envelope.Payload;
        var sourceRuleId = string.IsNullOrWhiteSpace(p.SourceRuleId)
            ? $"py:{p.ScraperId}:{p.Domain ?? "*"}:{p.FieldName ?? "*"}:{StableSlug(p.RuleName)}"
            : p.SourceRuleId!;

        // Look up the matching learning result; the optimizer needs at least
        // one AdaptiveLearningResult to anchor the rule (FK is non-null).
        // We bucket all stream-sourced rules under a single "stream" anchor
        // per scraper so the FK constraint is satisfied without inventing
        // fake metrics in AdaptiveLearningResult.
        var anchor = await GetOrCreateStreamAnchorAsync(p.ScraperId, envelope.RunId, cancellationToken);

        var existing = await _context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.RuleId == sourceRuleId, cancellationToken);

        var conditionsJson = p.Conditions?.GetRawText();
        var actionsJson = p.Actions?.GetRawText();
        var metadataJson = p.Metadata?.GetRawText();

        if (existing is null)
        {
            var rule = new AdaptiveLearningRule
            {
                AdaptiveLearningResultId = anchor.Id,
                RuleId = sourceRuleId,
                RuleName = Truncate(p.RuleName, 200),
                RuleDescription = Truncate(p.RuleDescription, 1000),
                RuleType = Truncate(p.RuleType, 50),
                RuleCategory = Truncate(p.RuleCategory, 50),
                ConditionsJson = conditionsJson,
                ActionsJson = actionsJson,
                Priority = p.Priority,
                ConfidenceScore = Clamp01(p.ConfidenceScore),
                ImpactScore = Clamp01(p.ImpactScore),
                ScraperId = p.ScraperId,
                Domain = Truncate(p.Domain, 255),
                FieldName = Truncate(p.FieldName, 100),
                RuleVersion = 1,
                IsActive = true,
                MetadataJson = metadataJson,
                CreatedAt = envelope.OccurredAt,
                UpdatedAt = envelope.OccurredAt,
            };
            await _context.AdaptiveLearningRules.AddAsync(rule, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await _broadcaster.BroadcastLearningRuleCreatedAsync(ToDto(rule), cancellationToken);
            // A newly-materialized rule changes both boards: it may
            // resolve an UnlearnedPatterns recommendation and it'll show
            // up in the RuleTypeEffectiveness / DomainQuality insights.
            await _broadcaster.BroadcastRecommendationsChangedAsync(
                $"rule-created:{rule.RuleId}", cancellationToken);
            await _broadcaster.BroadcastInsightsChangedAsync(
                $"rule-created:{rule.RuleId}", cancellationToken);
            _logger.LogInformation(
                "Materialized new learning rule {SourceRuleId} from scraper {ScraperId} (id={Id}, version=1)",
                sourceRuleId, p.ScraperId, rule.Id);
            return;
        }

        // Update path: bump RuleVersion if the conditions/actions actually
        // changed; never silently overwrite without a version bump because
        // the application-side cache is keyed on (RuleId, RuleVersion).
        var versionBumped = existing.ConditionsJson != conditionsJson
                         || existing.ActionsJson != actionsJson;

        existing.RuleName = Truncate(p.RuleName, 200);
        existing.RuleDescription = Truncate(p.RuleDescription, 1000);
        existing.RuleType = Truncate(p.RuleType, 50);
        existing.RuleCategory = Truncate(p.RuleCategory, 50);
        existing.ConditionsJson = conditionsJson;
        existing.ActionsJson = actionsJson;
        existing.Priority = p.Priority;
        existing.ConfidenceScore = Clamp01(p.ConfidenceScore);
        existing.ImpactScore = Clamp01(p.ImpactScore);
        existing.Domain = Truncate(p.Domain, 255);
        existing.FieldName = Truncate(p.FieldName, 100);
        existing.MetadataJson = metadataJson;
        existing.IsActive = true;
        existing.DeactivatedAt = null;
        existing.DeactivationReason = null;
        existing.UpdatedAt = envelope.OccurredAt;
        if (versionBumped) existing.RuleVersion += 1;

        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastLearningRuleUpdatedAsync(ToDto(existing), cancellationToken);
        _logger.LogInformation(
            "Updated learning rule {SourceRuleId} (id={Id}, version={Version}, versionBumped={Bumped})",
            sourceRuleId, existing.Id, existing.RuleVersion, versionBumped);
    }

    public async Task HandleRuleAppliedAsync(
        StreamEnvelope<LearningRuleAppliedPayload> envelope,
        CancellationToken cancellationToken = default)
    {
        var p = envelope.Payload;
        var rule = await _context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.RuleId == p.SourceRuleId, cancellationToken);
        if (rule is null)
        {
            _logger.LogWarning(
                "Received rule_applied for unknown rule {SourceRuleId} (run={RunId}); ignoring",
                p.SourceRuleId, envelope.RunId);
            return;
        }

        var outcome = ParseOutcome(p.Outcome);

        var application = new AdaptiveLearningRuleApplication
        {
            RuleId = rule.Id,
            ScraperRunId = p.ScraperRunId,
            BoatListingId = p.BoatListingId,
            AppliedAt = envelope.OccurredAt,
            Outcome = outcome,
            ExtractedFieldName = Truncate(p.FieldName, 100) ?? rule.FieldName,
            Domain = Truncate(p.Domain, 255) ?? rule.Domain,
            BeforeValue = p.BeforeValue,
            AfterValue = p.AfterValue,
            FailureReason = Truncate(p.FailureReason, 500),
            DurationMs = p.DurationMs,
            ContextJson = p.Context?.GetRawText(),
        };
        await _context.Set<AdaptiveLearningRuleApplication>().AddAsync(application, cancellationToken);

        rule.ApplicationCount += 1;
        if (outcome == AdaptiveLearningRuleOutcome.Succeeded) rule.SuccessCount += 1;
        rule.LastAppliedAt = envelope.OccurredAt;
        rule.UpdatedAt = DateTime.UtcNow;

        // Per-application EMA so the optimizer sees real-time performance
        // drift; the optimizer still does the canonical recomputation in
        // bulk on its scheduled run.
        const decimal weight = 0.2m;
        var sample = outcome == AdaptiveLearningRuleOutcome.Succeeded ? 1.0m : 0.0m;
        rule.PerformanceScore = Math.Clamp(
            rule.PerformanceScore * (1 - weight) + sample * weight,
            0m, 1m);

        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastLearningRuleAppliedAsync(
            rule.Id, p.Outcome, p.ScraperRunId, cancellationToken);
    }

    public async Task HandleRuleDeactivatedAsync(
        StreamEnvelope<LearningRuleDeactivatedPayload> envelope,
        CancellationToken cancellationToken = default)
    {
        var p = envelope.Payload;
        var rule = await _context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.RuleId == p.SourceRuleId, cancellationToken);
        if (rule is null)
        {
            _logger.LogWarning(
                "Received rule_deactivated for unknown rule {SourceRuleId}; ignoring",
                p.SourceRuleId);
            return;
        }

        if (!rule.IsActive)
        {
            _logger.LogDebug("Rule {SourceRuleId} already inactive; no-op", p.SourceRuleId);
            return;
        }

        rule.IsActive = false;
        rule.DeactivatedAt = envelope.OccurredAt;
        rule.DeactivationReason = Truncate(p.Reason, 500);
        rule.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastLearningRuleDeactivatedAsync(rule.Id, p.Reason, cancellationToken);
        _logger.LogInformation("Deactivated rule {SourceRuleId} (id={Id}) reason={Reason}",
            p.SourceRuleId, rule.Id, p.Reason);
    }

    public async Task HandleRuleMetricUpdatedAsync(
        StreamEnvelope<LearningRuleMetricUpdatedPayload> envelope,
        CancellationToken cancellationToken = default)
    {
        var p = envelope.Payload;
        var rule = await _context.AdaptiveLearningRules
            .FirstOrDefaultAsync(r => r.RuleId == p.SourceRuleId, cancellationToken);
        if (rule is null)
        {
            _logger.LogWarning(
                "Received rule_metric_updated for unknown rule {SourceRuleId}; ignoring",
                p.SourceRuleId);
            return;
        }

        if (p.ConfidenceScore.HasValue) rule.ConfidenceScore = Clamp01(p.ConfidenceScore.Value);
        if (p.ImpactScore.HasValue) rule.ImpactScore = Clamp01(p.ImpactScore.Value);
        if (p.PerformanceScore.HasValue) rule.PerformanceScore = Clamp01(p.PerformanceScore.Value);
        if (p.Priority.HasValue) rule.Priority = p.Priority.Value;
        rule.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastLearningRuleUpdatedAsync(ToDto(rule), cancellationToken);
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private async Task<AdaptiveLearningResult> GetOrCreateStreamAnchorAsync(
        int scraperId, int runId, CancellationToken cancellationToken)
    {
        var analysisId = $"stream-anchor:{scraperId}";
        var anchor = await _context.AdaptiveLearningResults
            .FirstOrDefaultAsync(r => r.AnalysisId == analysisId, cancellationToken);
        if (anchor is not null) return anchor;

        anchor = new AdaptiveLearningResult
        {
            ScraperId = scraperId,
            // ScraperRunId intentionally null — anchor rows are not tied
            // to any specific run, and the column is nullable for exactly
            // this reason.
            ScraperRunId = null,
            AnalysisId = analysisId,
            LearningMode = "stream",
            ImprovementType = "rule_proposed",
            Success = true,
            IsActive = true,
            LearningValue = 0m,
            ConfidenceScore = 0m,
            PerformanceImprovement = 0m,
            NewRulesCreated = 0,
            AdaptationsApplied = 0,
            PatternsDiscovered = 0,
            ModelUpdates = 0,
            ProcessingTimeMs = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await _context.AdaptiveLearningResults.AddAsync(anchor, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return anchor;
    }

    private static AdaptiveLearningRuleOutcome ParseOutcome(string s) => s?.ToLowerInvariant() switch
    {
        "succeeded" or "success" or "ok" => AdaptiveLearningRuleOutcome.Succeeded,
        "skipped" or "skip" => AdaptiveLearningRuleOutcome.Skipped,
        _ => AdaptiveLearningRuleOutcome.Failed,
    };

    private static decimal Clamp01(decimal value) => Math.Clamp(value, 0m, 1m);

    private static string? Truncate(string? value, int max)
    {
        if (value is null) return null;
        return value.Length <= max ? value : value[..max];
    }

    private static string StableSlug(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "rule";
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (ch == ' ' || ch == '-' || ch == '_') sb.Append('_');
        }
        return sb.Length == 0 ? "rule" : sb.ToString();
    }

    private static object ToDto(AdaptiveLearningRule rule) => new
    {
        id = rule.Id,
        ruleId = rule.RuleId,
        ruleName = rule.RuleName,
        ruleType = rule.RuleType,
        ruleCategory = rule.RuleCategory,
        scraperId = rule.ScraperId,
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
        lastAppliedAt = rule.LastAppliedAt,
        createdAt = rule.CreatedAt,
        updatedAt = rule.UpdatedAt,
    };
}
