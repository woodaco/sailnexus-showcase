using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Seeds the adaptive-learning tables so the nine
/// /admin/adaptive-learning tabs render real rows in the E2E stack.
/// In production these rows come from the Python extraction learner's
/// rule_proposed / rule_applied stream envelopes, which never flow inside
/// the E2E stack, so without this seeder every tab is an empty state and
/// AdaptiveLearning.feature had nothing to click.
///
/// Order 550: every rule and learning event carries a required foreign
/// key to a <c>ScraperConfiguration</c>, so this runs after
/// <see cref="E2EScraperSeeder"/> (500) and reuses its configurations.
///
/// The shape is chosen so the insight and recommendation providers fire
/// on real data instead of being stubbed (see docs/ADAPTIVE_LEARNING.md):
///   - scraper 1 owns four high-performing css_selector rules with recent
///     successful applications;
///   - scraper 2 owns four regex rules that fail most of their
///     applications, below the default 0.6 PerformanceThreshold, which
///     drives UnderperformingRulesRecommendation and, against the
///     css_selector group, RuleTypeEffectivenessInsight (which needs
///     three active rules per type, so one regex rule can be deactivated
///     by a scenario without the insight disappearing);
///   - scraper 3 owns two xpath rules that have never fired (drives
///     DormantScraperRecommendation) plus one superseded, inactive rule;
///   - one Optimization-category learning event drives
///     OptimizerRunSummaryInsight and the Events tab.
/// </summary>
public sealed class E2EAdaptiveLearningSeeder : IE2EPartialSeeder
{
    public int Order => 550;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.AdminAnalytics,
    };

    /// <summary>Prefix of every seeded <see cref="AdaptiveLearningRule.RuleId"/>.</summary>
    public const string RuleIdPrefix = "e2e-rule-";

    private sealed record RuleSpec(
        string Key,
        string Name,
        string Type,
        string Category,
        string Domain,
        string Field,
        decimal Performance,
        int Applications,
        int Successes);

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        var scrapers = await ctx.Db.ScraperConfigurations
            .OrderBy(s => s.Id)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync(ct);
        if (scrapers.Count < 3)
        {
            throw new InvalidOperationException(
                $"E2EAdaptiveLearningSeeder needs the three E2EScraperSeeder configurations; found {scrapers.Count}.");
        }

        var now = ctx.Builder.UtcNow;
        var healthy = scrapers[0].Id;
        var struggling = scrapers[1].Id;
        var dormant = scrapers[2].Id;

        // Rule-lifecycle event per scraper: the parent row every rule hangs
        // off (AdaptiveLearningRule.AdaptiveLearningResultId is required).
        var parents = new Dictionary<int, AdaptiveLearningResult>();
        foreach (var (scraperId, index) in new[] { healthy, struggling, dormant }.Select((id, i) => (id, i)))
        {
            parents[scraperId] = new AdaptiveLearningResult
            {
                ScraperId = scraperId,
                AnalysisId = $"e2e-learning-{index + 1}",
                LearningEventId = $"e2e-rule-proposed-{index + 1}",
                LearningValue = 0.6m,
                NewRulesCreated = 3,
                PatternsDiscovered = 2,
                LearningMode = "supervised",
                ProcessingTimeMs = 420,
                Success = true,
                CreatedAt = now.AddDays(-10 + index),
                UpdatedAt = now.AddDays(-10 + index),
                IsActive = true,
                ImprovementType = "rule_proposed",
                ConfidenceScore = 0.7m,
                EventCategory = LearningEventCategory.RuleLifecycle,
            };
        }

        var optimizerRun = new AdaptiveLearningResult
        {
            ScraperId = healthy,
            AnalysisId = "e2e-optimizer-run",
            LearningEventId = "e2e-optimizer-run",
            LearningValue = 0.8m,
            AdaptationsApplied = 2,
            PatternsDiscovered = 1,
            PerformanceImprovement = 0.05m,
            LearningMode = "optimization",
            ProcessingTimeMs = 1800,
            Success = true,
            CreatedAt = now.AddHours(-3),
            UpdatedAt = now.AddHours(-3),
            IsActive = true,
            ImprovementType = "optimization",
            ConfidenceScore = 0.9m,
            EventCategory = LearningEventCategory.Optimization,
        };

        ctx.Db.AdaptiveLearningResults.AddRange(parents.Values);
        ctx.Db.AdaptiveLearningResults.Add(optimizerRun);
        await ctx.Db.SaveChangesAsync(ct);

        var specs = new List<(int ScraperId, RuleSpec Spec)>
        {
            (healthy, new("price-1", "Price from listing header", "css_selector", "extraction", "yachtworld.com", "price", 0.92m, 6, 6)),
            (healthy, new("length-1", "Length from spec table", "css_selector", "extraction", "yachtworld.com", "length", 0.88m, 6, 5)),
            (healthy, new("year-1", "Year from title", "css_selector", "extraction", "yachtworld.com", "year", 0.86m, 6, 5)),
            (healthy, new("make-1", "Make from breadcrumb", "css_selector", "extraction", "yachtworld.com", "make", 0.90m, 6, 6)),
            (struggling, new("price-2", "Price from description text", "regex", "extraction", "boats.com", "price", 0.40m, 6, 2)),
            (struggling, new("location-2", "Location from footer", "regex", "extraction", "boats.com", "location", 0.35m, 6, 1)),
            (struggling, new("hull-2", "Hull material from notes", "regex", "validation", "boats.com", "hull_material", 0.45m, 6, 2)),
            (struggling, new("listed-2", "Listing date from sidebar", "regex", "extraction", "boats.com", "listed_at", 0.42m, 6, 2)),
            (dormant, new("price-3", "Price from legacy table", "xpath", "extraction", "sailboatlistings.com", "price", 0.50m, 0, 0)),
            (dormant, new("engine-3", "Engine hours from specs", "xpath", "extraction", "sailboatlistings.com", "engine_hours", 0.50m, 0, 0)),
        };

        var rules = new List<AdaptiveLearningRule>();
        foreach (var (scraperId, spec) in specs)
        {
            rules.Add(new AdaptiveLearningRule
            {
                AdaptiveLearningResultId = parents[scraperId].Id,
                RuleId = RuleIdPrefix + spec.Key,
                RuleName = spec.Name,
                RuleDescription = $"Extracts {spec.Field} on {spec.Domain} ({spec.Type}).",
                RuleType = spec.Type,
                RuleCategory = spec.Category,
                ConditionsJson = $"[{{\"field\":\"{spec.Field}\",\"op\":\"missing\"}}]",
                ActionsJson = $"[{{\"type\":\"{spec.Type}\",\"target\":\"{spec.Field}\"}}]",
                Priority = 50,
                ConfidenceScore = 0.7m,
                ImpactScore = 0.5m,
                ApplicationCount = spec.Applications,
                SuccessCount = spec.Successes,
                IsActive = true,
                CreatedAt = now.AddDays(-9),
                UpdatedAt = now.AddDays(-1),
                LastAppliedAt = spec.Applications > 0 ? now.AddHours(-2) : null,
                PerformanceScore = spec.Performance,
                ScraperId = scraperId,
                Domain = spec.Domain,
                FieldName = spec.Field,
            });
        }

        // One retired rule so the Rules tab shows an inactive row and the
        // detail page's deactivation banner has a real precedent.
        rules.Add(new AdaptiveLearningRule
        {
            AdaptiveLearningResultId = parents[dormant].Id,
            RuleId = RuleIdPrefix + "superseded-3",
            RuleName = "Price from old listing layout",
            RuleDescription = "Replaced when the site moved prices into the header.",
            RuleType = "xpath",
            RuleCategory = "extraction",
            Priority = 10,
            ConfidenceScore = 0.5m,
            ImpactScore = 0.2m,
            IsActive = false,
            CreatedAt = now.AddDays(-30),
            UpdatedAt = now.AddDays(-5),
            DeactivatedAt = now.AddDays(-5),
            DeactivationReason = "Replaced by the header price rule.",
            DeactivationCategory = LearningRuleDeactivationCategory.Superseded,
            PerformanceScore = 0.3m,
            ScraperId = dormant,
            Domain = "sailboatlistings.com",
            FieldName = "price",
        });

        ctx.Db.AdaptiveLearningRules.AddRange(rules);
        await ctx.Db.SaveChangesAsync(ct);

        // Applications back the counts above, inside the optimizer window,
        // so the performance and rule-detail views agree with the rows.
        var applications = new List<AdaptiveLearningRuleApplication>();
        foreach (var rule in rules.Where(r => r.ApplicationCount > 0))
        {
            for (var i = 0; i < rule.ApplicationCount; i++)
            {
                var succeeded = i < rule.SuccessCount;
                applications.Add(new AdaptiveLearningRuleApplication
                {
                    RuleId = rule.Id,
                    AppliedAt = now.AddHours(-(i * 6 + 2)),
                    Outcome = succeeded ? AdaptiveLearningRuleOutcome.Succeeded : AdaptiveLearningRuleOutcome.Failed,
                    ExtractedFieldName = rule.FieldName,
                    Domain = rule.Domain,
                    BeforeValue = null,
                    AfterValue = succeeded ? "extracted" : null,
                    DurationMs = 12 + i,
                    FailureReason = succeeded ? null : "selector matched no element",
                });
            }
        }

        ctx.Db.AdaptiveLearningRuleApplications.AddRange(applications);
        await ctx.Db.SaveChangesAsync(ct);
    }
}
