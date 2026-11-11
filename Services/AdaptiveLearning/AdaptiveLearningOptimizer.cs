using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Real optimizer for adaptive learning rules. Reads every threshold from
/// <see cref="AdaptiveLearningConfiguration"/> — nothing hardcoded — and
/// publishes <c>rule_metric_updated</c> / <c>rule_deactivated</c> envelopes
/// onto the <c>scraper:learning_rules</c> stream after each change so
/// Python's <c>LearnedRulesService</c> invalidates its cache through the
/// stream consumer rather than waiting on TTL.
/// </summary>
public sealed class AdaptiveLearningOptimizer : IAdaptiveLearningOptimizer
{
    private readonly SailboatNexusContext _context;
    private readonly ISemanticBroadcaster _broadcaster;
    private readonly ILearningRulePublisher _streamPublisher;
    private readonly ILogger<AdaptiveLearningOptimizer> _logger;

    public AdaptiveLearningOptimizer(
        SailboatNexusContext context,
        ISemanticBroadcaster broadcaster,
        ILearningRulePublisher streamPublisher,
        ILogger<AdaptiveLearningOptimizer> logger)
    {
        _context = context;
        _broadcaster = broadcaster;
        _streamPublisher = streamPublisher;
        _logger = logger;
    }

    public async Task<AdaptiveLearningOptimizationSummary> OptimizeAsync(
        int? scraperId, CancellationToken cancellationToken = default)
    {
        var startedAt = DateTime.UtcNow;
        var config = await LoadConfigAsync(cancellationToken);

        if (!config.AutoOptimization && scraperId is null)
        {
            // Recurring path is gated by AutoOptimization. Manual calls
            // (with explicit scraperId) bypass the gate so admins can
            // still trigger a one-off optimization from the UI.
            _logger.LogInformation("Skipping recurring optimization: AutoOptimization=false");
            return new AdaptiveLearningOptimizationSummary
            {
                ScrapersProcessed = 0,
                RulesEvaluated = 0,
                RulesDeactivated = 0,
                PrioritiesAdjusted = 0,
                RulesPrunedByCap = 0,
                ChangesMade = 0,
                StartedAt = startedAt,
                FinishedAt = DateTime.UtcNow,
                Notes = { "Skipped — AutoOptimization disabled" },
            };
        }

        var scrapers = scraperId.HasValue
            ? new List<int> { scraperId.Value }
            : await _context.AdaptiveLearningRules
                .Where(r => r.IsActive)
                .Select(r => r.ScraperId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var totalEvaluated = 0;
        var totalDeactivated = 0;
        var totalAdjusted = 0;
        var totalPruned = 0;
        var notes = new List<string>();

        // Orphan archive sweep runs once per OptimizeAsync (not once per
        // scraper) since it's a global cleanup. Skip when an explicit
        // scraperId was passed — admin one-off optimize shouldn't trigger
        // a system-wide orphan sweep.
        if (scraperId is null)
        {
            var orphansArchived = await ArchiveOrphanRulesAsync(config, cancellationToken);
            if (orphansArchived > 0)
            {
                totalDeactivated += orphansArchived;
                notes.Add($"Archived {orphansArchived} orphan rules (scraper deleted > {config.OrphanRuleArchiveDays}d ago)");
            }
        }

        for (var i = 0; i < scrapers.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sid = scrapers[i];

            await _broadcaster.BroadcastOptimizationStartedAsync(sid, cancellationToken);

            var (evaluated, deactivated, adjusted, pruned, scraperNotes) =
                await OptimizeSingleScraperAsync(sid, config, cancellationToken);

            totalEvaluated += evaluated;
            totalDeactivated += deactivated;
            totalAdjusted += adjusted;
            totalPruned += pruned;
            notes.AddRange(scraperNotes);

            var percent = (i + 1) * 100.0 / Math.Max(1, scrapers.Count);
            await _broadcaster.BroadcastOptimizationProgressAsync(
                sid, percent, $"scraper {i + 1}/{scrapers.Count}", cancellationToken);

            await _broadcaster.BroadcastOptimizationFinishedAsync(sid, new
            {
                rulesEvaluated = evaluated,
                rulesDeactivated = deactivated,
                prioritiesAdjusted = adjusted,
                rulesPrunedByCap = pruned,
            }, cancellationToken);
        }

        // After every optimizer run, both Recommendations and Insights
        // need to recompute (deactivations + perf score shifts move both
        // boards). The frontend store debounces the refresh.
        if (scrapers.Count > 0)
        {
            await _broadcaster.BroadcastRecommendationsChangedAsync(
                $"optimizer-run:{scrapers.Count}-scrapers", cancellationToken);
            await _broadcaster.BroadcastInsightsChangedAsync(
                $"optimizer-run:{scrapers.Count}-scrapers", cancellationToken);
        }

        var summary = new AdaptiveLearningOptimizationSummary
        {
            ScrapersProcessed = scrapers.Count,
            RulesEvaluated = totalEvaluated,
            RulesDeactivated = totalDeactivated,
            PrioritiesAdjusted = totalAdjusted,
            RulesPrunedByCap = totalPruned,
            ChangesMade = totalDeactivated + totalAdjusted + totalPruned,
            StartedAt = startedAt,
            FinishedAt = DateTime.UtcNow,
            Notes = notes,
        };

        _logger.LogInformation(
            "Optimization complete: scrapers={Scrapers}, evaluated={Eval}, deactivated={Deact}, adjusted={Adj}, pruned={Pruned}",
            summary.ScrapersProcessed, summary.RulesEvaluated, summary.RulesDeactivated,
            summary.PrioritiesAdjusted, summary.RulesPrunedByCap);

        return summary;
    }

    private async Task<(int evaluated, int deactivated, int adjusted, int pruned, List<string> notes)>
        OptimizeSingleScraperAsync(
            int scraperId,
            AdaptiveLearningConfiguration config,
            CancellationToken cancellationToken)
    {
        var notes = new List<string>();
        var rules = await _context.AdaptiveLearningRules
            .Where(r => r.ScraperId == scraperId)
            .ToListAsync(cancellationToken);

        if (rules.Count == 0)
        {
            notes.Add($"Scraper {scraperId}: no rules to optimize");
            return (0, 0, 0, 0, notes);
        }

        var ruleIds = rules.Select(r => r.Id).ToList();
        var windowDays = Math.Max(1, config.OptimizerWindowDays);
        var since = DateTime.UtcNow.AddDays(-windowDays);

        // Recompute aggregates from the real applications table (the
        // single source of truth) over the operator-configured window.
        var stats = await _context.Set<AdaptiveLearningRuleApplication>()
            .Where(a => ruleIds.Contains(a.RuleId) && a.AppliedAt >= since)
            .GroupBy(a => a.RuleId)
            .Select(g => new
            {
                RuleId = g.Key,
                Total = g.Count(),
                Succeeded = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded),
                Failed = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Failed),
                AvgDurationMs = g.Average(a => (double?)a.DurationMs) ?? 0d,
            })
            .ToDictionaryAsync(x => x.RuleId, cancellationToken);

        var deactivated = 0;
        var adjusted = 0;
        var metricChanges = new List<(AdaptiveLearningRule rule, decimal oldScore)>();

        foreach (var rule in rules.Where(r => r.IsActive))
        {
            stats.TryGetValue(rule.Id, out var s);
            var total = s?.Total ?? 0;
            var succeeded = s?.Succeeded ?? 0;
            var successRate = total > 0 ? (decimal)succeeded / total : rule.PerformanceScore;

            var oldScore = rule.PerformanceScore;
            rule.PerformanceScore = Math.Clamp(successRate, 0m, 1m);
            // Track for stream publication — only meaningful drift.
            if (total > 0 && Math.Abs(rule.PerformanceScore - oldScore) > 0.01m)
            {
                metricChanges.Add((rule, oldScore));
            }

            // Deactivate rules whose recent success rate is below the
            // operator-configured floor. The application-count floor is
            // tunable via AdaptiveLearningConfiguration.MinApplicationsBeforeDeactivation
            // (W11-1) — brand-new rules with a noisy success rate are kept
            // alive long enough to demonstrate value before pruning.
            var minApplications = Math.Max(1, config.MinApplicationsBeforeDeactivation);
            if (total >= minApplications && successRate < config.PerformanceThreshold)
            {
                rule.IsActive = false;
                rule.DeactivatedAt = DateTime.UtcNow;
                rule.DeactivationReason =
                    $"Optimizer: successRate {successRate:P0} < threshold {config.PerformanceThreshold:P0} over {total} applications";
                rule.DeactivationCategory = LearningRuleDeactivationCategory.PoorPerformance;
                rule.UpdatedAt = DateTime.UtcNow;
                deactivated++;
                await _broadcaster.BroadcastLearningRuleDeactivatedAsync(
                    rule.Id, rule.DeactivationReason, cancellationToken);
                // Stream-side notification so Python's cache invalidates
                // before TTL. RuleId field on the payload is the source-rule
                // id (Python's correlator), not the .NET primary key.
                if (!string.IsNullOrEmpty(rule.RuleId))
                {
                    await _streamPublisher.PublishRuleDeactivatedAsync(
                        new LearningRuleDeactivatedPayload
                        {
                            SourceRuleId = rule.RuleId,
                            Reason = rule.DeactivationReason!,
                        }, cancellationToken);
                }
                else
                {
                    // W11-2: empty RuleId means the .NET-side rule has no
                    // Python correlator, so the stream-side invalidation
                    // can't reach Python's cache — Python will wait out the
                    // TTL instead. This is observable so an operator can
                    // backfill the RuleId rather than silently degrading.
                    _logger.LogWarning(
                        "Rule {RulePk} deactivated but RuleId is empty — Python cache invalidation skipped; cache will fall through TTL ({Reason})",
                        rule.Id, rule.DeactivationReason);
                }
                continue;
            }

            // Bayesian-ish priority adjustment, gated on enough samples
            // to avoid swinging on the first three applications.
            if (total >= 3)
            {
                var targetPriority = (int)Math.Round(
                    successRate * 50m + Math.Min(total / 10m, 50m));
                var delta = targetPriority - rule.Priority;
                if (Math.Abs(delta) > 10)
                {
                    var shift = (int)Math.Round(delta * config.LearningRate);
                    if (shift != 0)
                    {
                        rule.Priority += shift;
                        rule.UpdatedAt = DateTime.UtcNow;
                        adjusted++;
                    }
                }
            }
        }

        // Cap active rules per scraper. Keep top-priority, deactivate
        // the surplus with a tagged DeactivationReason so admins can
        // see why they got pruned.
        var pruned = 0;
        var active = rules.Where(r => r.IsActive)
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.PerformanceScore)
            .ToList();
        if (active.Count > config.MaxRulesPerScraper)
        {
            var surplus = active.Skip(config.MaxRulesPerScraper).ToList();
            foreach (var rule in surplus)
            {
                rule.IsActive = false;
                rule.DeactivatedAt = DateTime.UtcNow;
                rule.DeactivationReason =
                    $"Optimizer: pruned over MaxRulesPerScraper cap ({config.MaxRulesPerScraper})";
                rule.DeactivationCategory = LearningRuleDeactivationCategory.Superseded;
                rule.UpdatedAt = DateTime.UtcNow;
                pruned++;
                await _broadcaster.BroadcastLearningRuleDeactivatedAsync(
                    rule.Id, rule.DeactivationReason, cancellationToken);
                if (!string.IsNullOrEmpty(rule.RuleId))
                {
                    await _streamPublisher.PublishRuleDeactivatedAsync(
                        new LearningRuleDeactivatedPayload
                        {
                            SourceRuleId = rule.RuleId,
                            Reason = rule.DeactivationReason!,
                        }, cancellationToken);
                }
                else
                {
                    // W11-2: see PoorPerformance branch above — empty RuleId
                    // suppresses the Python stream invalidation. Log so the
                    // mismatch surfaces in operator metrics.
                    _logger.LogWarning(
                        "Rule {RulePk} pruned over cap but RuleId is empty — Python cache invalidation skipped; cache will fall through TTL ({Reason})",
                        rule.Id, rule.DeactivationReason);
                }
            }
            notes.Add(
                $"Scraper {scraperId}: pruned {pruned} rules over cap ({active.Count} → {config.MaxRulesPerScraper})");
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Now that everything's persisted, emit one rule_metric_updated
        // envelope per rule whose score actually moved. This lands in
        // Python's stream consumer and invalidates the local rule cache.
        foreach (var (rule, _) in metricChanges)
        {
            if (string.IsNullOrEmpty(rule.RuleId))
            {
                // W11-2: see PoorPerformance branch — empty RuleId means
                // the metric update can't reach Python's rule cache.
                _logger.LogWarning(
                    "Rule {RulePk} metric updated but RuleId is empty — Python rule_metric_updated event suppressed; cache will fall through TTL",
                    rule.Id);
                continue;
            }
            await _streamPublisher.PublishRuleMetricUpdatedAsync(
                new LearningRuleMetricUpdatedPayload
                {
                    SourceRuleId = rule.RuleId,
                    ConfidenceScore = rule.ConfidenceScore,
                    ImpactScore = rule.ImpactScore,
                    PerformanceScore = rule.PerformanceScore,
                    Priority = rule.Priority,
                }, cancellationToken);
        }

        return (rules.Count, deactivated, adjusted, pruned, notes);
    }

    /// <summary>
    /// Archives rules whose scraper config no longer exists. The window is
    /// driven by <see cref="AdaptiveLearningConfiguration.OrphanRuleArchiveDays"/>
    /// so operators can tune how long deleted scrapers' rules linger before
    /// auto-archive — useful when a scraper config is re-created shortly
    /// after deletion (e.g. accidental delete reverts).
    /// </summary>
    private async Task<int> ArchiveOrphanRulesAsync(
        AdaptiveLearningConfiguration config, CancellationToken cancellationToken)
    {
        var threshold = DateTime.UtcNow.AddDays(-Math.Max(1, config.OrphanRuleArchiveDays));
        var liveScraperIds = await _context.ScraperConfigurations
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);
        var orphans = await _context.AdaptiveLearningRules
            .Where(r => r.IsActive
                        && !liveScraperIds.Contains(r.ScraperId)
                        && r.UpdatedAt < threshold)
            .ToListAsync(cancellationToken);

        if (orphans.Count == 0) return 0;

        foreach (var rule in orphans)
        {
            rule.IsActive = false;
            rule.DeactivatedAt = DateTime.UtcNow;
            rule.DeactivationReason =
                $"Orphan sweep: owning scraper #{rule.ScraperId} deleted, rule untouched > {config.OrphanRuleArchiveDays}d";
            rule.DeactivationCategory = LearningRuleDeactivationCategory.OrphanedScraper;
            rule.UpdatedAt = DateTime.UtcNow;
            await _broadcaster.BroadcastLearningRuleDeactivatedAsync(
                rule.Id, rule.DeactivationReason, cancellationToken);
            if (!string.IsNullOrEmpty(rule.RuleId))
            {
                await _streamPublisher.PublishRuleDeactivatedAsync(
                    new LearningRuleDeactivatedPayload
                    {
                        SourceRuleId = rule.RuleId,
                        Reason = rule.DeactivationReason!,
                    }, cancellationToken);
            }
            else
            {
                // W11-2: orphan rules with empty RuleId can't be propagated
                // to Python — usually fine (Python won't have them either),
                // but log so we can see if a hot-path source rule went
                // un-correlated.
                _logger.LogWarning(
                    "Orphan rule {RulePk} archived but RuleId is empty — Python cache invalidation skipped",
                    rule.Id);
            }
        }
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Orphan sweep archived {Count} rules", orphans.Count);
        return orphans.Count;
    }

    private async Task<AdaptiveLearningConfiguration> LoadConfigAsync(CancellationToken cancellationToken)
    {
        var row = await _context.AdaptiveLearningConfigurations
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (row is not null) return row;

        row = new AdaptiveLearningConfiguration();
        await _context.AdaptiveLearningConfigurations.AddAsync(row, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return row;
    }
}
