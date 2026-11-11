using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Hosted;

/// <summary>
/// Seeds a small <b>synthetic</b> adaptive-learning bundle for UI demos.
///
/// OPT-IN ONLY. By default the seeder no-ops in every environment so the
/// admin dashboards reflect the <i>real</i> learning state — empty until a
/// scrape publishes rule_proposed / rule_applied envelopes. Synthetic rows
/// otherwise mask a cold/dead loop behind cards that look alive. Set
/// <c>AdaptiveLearning:SeedSyntheticDevData=true</c> (non-Production only) to
/// inject the demo bundle on boot.
///
/// Idempotent: keyed on the marker rule_id <c>synthetic_seed_marker_2026_05</c>.
/// If that row exists the seeder no-ops (so restarting the stack never
/// produces duplicate rows). NEVER seeds in Production.
/// </summary>
public sealed class AdaptiveLearningDevSeederHostedService : BackgroundService
{
    private const string SeedMarkerRuleId = "synthetic_seed_marker_2026_05";
    private const string SeedAnchorAnalysisId = "stream-anchor:synthetic-seeder";
    private const string SeedEnabledConfigKey = "AdaptiveLearning:SeedSyntheticDevData";
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(15);

    private readonly IServiceProvider _services;
    private readonly IHostEnvironment _env;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdaptiveLearningDevSeederHostedService> _logger;

    public AdaptiveLearningDevSeederHostedService(
        IServiceProvider services,
        IHostEnvironment env,
        IConfiguration configuration,
        ILogger<AdaptiveLearningDevSeederHostedService> logger)
    {
        _services = services;
        _env = env;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_env.IsProduction())
        {
            _logger.LogDebug("AdaptiveLearningDevSeeder: skipped in Production");
            return;
        }

        // Opt-in only. Default OFF so the admin UI shows the real (cold)
        // learning state rather than synthetic cards that mask a dead loop.
        if (!_configuration.GetValue<bool>(SeedEnabledConfigKey))
        {
            _logger.LogInformation(
                "AdaptiveLearningDevSeeder: disabled (set {Key}=true to seed synthetic demo data)",
                SeedEnabledConfigKey);
            return;
        }

        // Give EF migrations + competing seeders a chance to settle before
        // we touch the tables. Cheaper than fighting for a write lock.
        try { await Task.Delay(StartDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        try
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var alreadySeeded = await db.AdaptiveLearningRules
                .AsNoTracking()
                .AnyAsync(r => r.RuleId == SeedMarkerRuleId, stoppingToken);
            if (alreadySeeded)
            {
                _logger.LogInformation("AdaptiveLearningDevSeeder: marker rule already present; skip");
                return;
            }

            // Pick a real scraper to attribute synthetic data to so the
            // ScrapersTab profile cards actually render. Falls back to
            // ScraperId=0 if no scrapers exist yet (which the FE handles).
            var scraperId = await db.ScraperConfigurations
                .AsNoTracking()
                .OrderBy(s => s.Id)
                .Select(s => (int?)s.Id)
                .FirstOrDefaultAsync(stoppingToken) ?? 0;

            var anchor = await GetOrCreateSyntheticAnchorAsync(db, scraperId, stoppingToken);

            var now = DateTime.UtcNow;
            var rng = new Random(42); // deterministic so runs reproduce

            var rules = new[]
            {
                MakeRule(anchor.Id, SeedMarkerRuleId, "Synthetic VALIDATION marker",
                    "VALIDATION", "extraction", scraperId, "yachtworld.com", "price",
                    priority: 80, confidence: 0.85m, impact: 0.7m, now),
                MakeRule(anchor.Id, "synthetic_normalization_length_ft", "Normalize length to feet",
                    "NORMALIZATION", "extraction", scraperId, "boats.com", "length_ft",
                    priority: 70, confidence: 0.92m, impact: 0.6m, now),
                MakeRule(anchor.Id, "synthetic_fallback_year_from_title", "Extract year from listing title",
                    "FALLBACK", "extraction", scraperId, "sailboatlistings.com", "year",
                    priority: 50, confidence: 0.62m, impact: 0.55m, now),
            };
            await db.AdaptiveLearningRules.AddRangeAsync(rules, stoppingToken);
            await db.SaveChangesAsync(stoppingToken);

            // Spread 50 applications across the last 14 days with a realistic
            // outcome mix per rule type. EMA on the rule.PerformanceScore is
            // recomputed inline so the Performance tab shows non-flat scores
            // immediately.
            var applications = new List<AdaptiveLearningRuleApplication>(50);
            foreach (var rule in rules)
            {
                var sampleCount = rng.Next(12, 22);
                for (var i = 0; i < sampleCount; i++)
                {
                    var ageDays = rng.NextDouble() * 14.0;
                    var appliedAt = now.AddDays(-ageDays);

                    // Distribution per rule type: VALIDATION ~ 85% success,
                    // NORMALIZATION ~ 92%, FALLBACK ~ 65%.
                    var successProb = rule.RuleType switch
                    {
                        "VALIDATION" => 0.85,
                        "NORMALIZATION" => 0.92,
                        _ => 0.65,
                    };
                    var roll = rng.NextDouble();
                    var outcome = roll < successProb
                        ? AdaptiveLearningRuleOutcome.Succeeded
                        : roll < successProb + 0.10
                            ? AdaptiveLearningRuleOutcome.Skipped
                            : AdaptiveLearningRuleOutcome.Failed;

                    applications.Add(new AdaptiveLearningRuleApplication
                    {
                        RuleId = rule.Id,
                        ScraperRunId = null,
                        BoatListingId = null,
                        AppliedAt = appliedAt,
                        Outcome = outcome,
                        ExtractedFieldName = rule.FieldName,
                        Domain = rule.Domain,
                        BeforeValue = outcome == AdaptiveLearningRuleOutcome.Failed ? "raw_value" : null,
                        AfterValue = outcome == AdaptiveLearningRuleOutcome.Succeeded ? "normalized_value" : null,
                        FailureReason = outcome == AdaptiveLearningRuleOutcome.Failed
                            ? (rng.NextDouble() < 0.5 ? "regex_failed" : "empty_after_normalize")
                            : null,
                        DurationMs = rng.Next(2, 25),
                        ContextJson = null,
                    });

                    rule.ApplicationCount += 1;
                    if (outcome == AdaptiveLearningRuleOutcome.Succeeded) rule.SuccessCount += 1;

                    const decimal weight = 0.2m;
                    var sample = outcome == AdaptiveLearningRuleOutcome.Succeeded ? 1.0m : 0.0m;
                    rule.PerformanceScore = Math.Clamp(
                        rule.PerformanceScore * (1 - weight) + sample * weight, 0m, 1m);
                    rule.LastAppliedAt = applications[^1].AppliedAt;
                }
            }
            await db.Set<AdaptiveLearningRuleApplication>()
                .AddRangeAsync(applications, stoppingToken);
            await db.SaveChangesAsync(stoppingToken);

            _logger.LogInformation(
                "AdaptiveLearningDevSeeder: seeded {RuleCount} rules + {AppCount} applications for scraper {ScraperId}",
                rules.Length, applications.Count, scraperId);
        }
        catch (OperationCanceledException) { /* shutdown */ }
        catch (Exception ex)
        {
            // Seeding is best-effort — never crash the host on a seed failure.
            _logger.LogError(ex, "AdaptiveLearningDevSeeder: failed (non-fatal)");
        }
    }

    private static AdaptiveLearningRule MakeRule(
        int anchorId, string ruleId, string name, string type, string category,
        int scraperId, string domain, string field,
        int priority, decimal confidence, decimal impact, DateTime now) => new()
    {
        AdaptiveLearningResultId = anchorId,
        RuleId = ruleId,
        RuleName = name,
        RuleDescription = $"Synthetic {type.ToLowerInvariant()} rule for /{domain}/{field}",
        RuleType = type,
        RuleCategory = category,
        ConditionsJson = $$"""{"domain":"{{domain}}","field_name":"{{field}}"}""",
        ActionsJson = $$"""{"kind":"{{type}}","field_name":"{{field}}"}""",
        Priority = priority,
        ConfidenceScore = confidence,
        ImpactScore = impact,
        PerformanceScore = confidence,
        ScraperId = scraperId,
        Domain = domain,
        FieldName = field,
        RuleVersion = 1,
        IsActive = true,
        CreatedAt = now.AddDays(-14),
        UpdatedAt = now,
    };

    private static async Task<AdaptiveLearningResult> GetOrCreateSyntheticAnchorAsync(
        SailboatNexusContext db, int scraperId, CancellationToken ct)
    {
        var existing = await db.AdaptiveLearningResults
            .FirstOrDefaultAsync(r => r.AnalysisId == SeedAnchorAnalysisId, ct);
        if (existing is not null) return existing;

        var anchor = new AdaptiveLearningResult
        {
            ScraperId = scraperId,
            ScraperRunId = null,
            AnalysisId = SeedAnchorAnalysisId,
            LearningMode = "synthetic-seed",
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
        await db.AdaptiveLearningResults.AddAsync(anchor, ct);
        await db.SaveChangesAsync(ct);
        return anchor;
    }
}
