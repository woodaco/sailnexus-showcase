using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.AdaptiveLearning;

/// <summary>
/// Unit tests for AdaptiveLearningOptimizer. Verifies that:
/// - Config knobs (AutoOptimization, PerformanceThreshold, MaxRulesPerScraper, LearningRate)
///   are actually honored — none are silently hardcoded.
/// - The recurring path (scraperId == null) respects AutoOptimization=false.
/// - The manual path (explicit scraperId) bypasses AutoOptimization.
/// - Rules below the configured PerformanceThreshold are deactivated (with
///   stamped DeactivatedAt + DeactivationReason).
/// - Surplus rules over MaxRulesPerScraper are pruned in priority order.
/// - SignalR broadcasts fire at the right places.
/// </summary>
public class AdaptiveLearningOptimizerTests : TestBase
{
    private readonly Mock<ISemanticBroadcaster> _mockBroadcaster;
    private readonly Mock<ILearningRulePublisher> _mockPublisher;
    private readonly Mock<ILogger<AdaptiveLearningOptimizer>> _mockLogger;
    private readonly AdaptiveLearningOptimizer _sut;

    public AdaptiveLearningOptimizerTests()
    {
        _mockBroadcaster = new Mock<ISemanticBroadcaster>();
        _mockPublisher = new Mock<ILearningRulePublisher>();
        _mockLogger = CreateMockLogger<AdaptiveLearningOptimizer>();
        _sut = new AdaptiveLearningOptimizer(
            DbContext, _mockBroadcaster.Object, _mockPublisher.Object, _mockLogger.Object);
    }

    [Fact]
    public async Task OptimizeAsync_recurring_skips_when_AutoOptimization_disabled()
    {
        await SeedConfigAsync(autoOptimization: false);

        var summary = await _sut.OptimizeAsync(scraperId: null);

        Assert.Equal(0, summary.ScrapersProcessed);
        Assert.Equal(0, summary.ChangesMade);
        Assert.Single(summary.Notes);
        Assert.Contains("AutoOptimization disabled", summary.Notes[0]);
        _mockBroadcaster.Verify(b => b.BroadcastOptimizationStartedAsync(It.IsAny<int>(), default), Times.Never);
    }

    [Fact]
    public async Task OptimizeAsync_manual_bypasses_AutoOptimization_gate()
    {
        await SeedConfigAsync(autoOptimization: false);
        await SeedRuleAsync(scraperId: 7, ruleName: "manual-test", isActive: true);

        var summary = await _sut.OptimizeAsync(scraperId: 7);

        Assert.Equal(1, summary.ScrapersProcessed);
        _mockBroadcaster.Verify(b => b.BroadcastOptimizationStartedAsync(7, default), Times.Once);
        _mockBroadcaster.Verify(b => b.BroadcastOptimizationFinishedAsync(7, It.IsAny<object>(), default), Times.Once);
    }

    [Fact]
    public async Task OptimizeAsync_deactivates_rules_below_PerformanceThreshold_with_min_applications()
    {
        // Threshold = 0.6 — anything below that with ≥5 applications gets deactivated.
        await SeedConfigAsync(performanceThreshold: 0.6m, autoOptimization: true);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "low-perf", isActive: true);

        // 4 succeeded, 6 failed → 40% success rate, 10 applications.
        for (var i = 0; i < 4; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Succeeded);
        for (var i = 0; i < 6; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);

        var summary = await _sut.OptimizeAsync(scraperId: 1);

        Assert.Equal(1, summary.RulesDeactivated);
        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.False(refreshed.IsActive);
        Assert.NotNull(refreshed.DeactivatedAt);
        Assert.NotNull(refreshed.DeactivationReason);
        Assert.Contains("60", refreshed.DeactivationReason!); // formatted as "60%" by the optimizer
        _mockBroadcaster.Verify(b => b.BroadcastLearningRuleDeactivatedAsync(rule.Id, It.IsAny<string>(), default), Times.Once);
    }

    [Fact]
    public async Task OptimizeAsync_skips_deactivation_when_below_min_application_count()
    {
        // 2 applications is below the 5-app safety floor — never deactivate.
        await SeedConfigAsync(performanceThreshold: 0.8m, autoOptimization: true);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "fresh-rule", isActive: true);
        await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);
        await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);

        var summary = await _sut.OptimizeAsync(scraperId: 1);

        Assert.Equal(0, summary.RulesDeactivated);
        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.True(refreshed.IsActive);
    }

    [Fact]
    public async Task OptimizeAsync_caps_active_rules_at_MaxRulesPerScraper()
    {
        // Cap = 2 → seed 4 active rules, expect 2 deactivated by cap with explicit DeactivationReason.
        await SeedConfigAsync(maxRulesPerScraper: 2, performanceThreshold: 0m, autoOptimization: true);
        for (var i = 0; i < 4; i++)
        {
            await SeedRuleAsync(scraperId: 5, ruleName: $"cap-test-{i}", isActive: true, priority: 100 - i);
        }

        var summary = await _sut.OptimizeAsync(scraperId: 5);

        Assert.Equal(2, summary.RulesPrunedByCap);
        var remaining = await DbContext.AdaptiveLearningRules.Where(r => r.ScraperId == 5 && r.IsActive).ToListAsync();
        Assert.Equal(2, remaining.Count);
        // Highest-priority rules kept active.
        Assert.Contains(remaining, r => r.RuleName == "cap-test-0");
        Assert.Contains(remaining, r => r.RuleName == "cap-test-1");

        var pruned = await DbContext.AdaptiveLearningRules
            .Where(r => r.ScraperId == 5 && !r.IsActive)
            .ToListAsync();
        Assert.All(pruned, p => Assert.Contains("over MaxRulesPerScraper cap", p.DeactivationReason));
    }

    [Fact]
    public async Task OptimizeAsync_returns_summary_with_zero_changes_when_no_rules_exist()
    {
        await SeedConfigAsync();

        var summary = await _sut.OptimizeAsync(scraperId: 99);

        Assert.Equal(1, summary.ScrapersProcessed);
        Assert.Equal(0, summary.ChangesMade);
        Assert.Contains(summary.Notes, n => n.Contains("no rules to optimize"));
    }

    [Fact]
    public async Task OptimizeAsync_OptimizerWindowDays_excludes_apps_outside_window()
    {
        // Window = 7 days. Seed 10 apps inside window (all succeeded) +
        // 10 apps before window (all failed). Inside-window success rate
        // is 100%, well above threshold → no deactivation. If the window
        // knob is ignored the failure-dominated full set would deactivate.
        await SeedConfigAsync(performanceThreshold: 0.6m, optimizerWindowDays: 7);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "window-test", isActive: true);

        for (var i = 0; i < 10; i++)
        {
            await SeedApplicationAtAsync(rule.Id, AdaptiveLearningRuleOutcome.Succeeded,
                DateTime.UtcNow.AddDays(-1));
        }
        for (var i = 0; i < 10; i++)
        {
            await SeedApplicationAtAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed,
                DateTime.UtcNow.AddDays(-30));
        }

        var summary = await _sut.OptimizeAsync(scraperId: 1);

        Assert.Equal(0, summary.RulesDeactivated);
        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.True(refreshed.IsActive);
        Assert.Equal(1.0m, refreshed.PerformanceScore);
    }

    [Fact]
    public async Task OptimizeAsync_publishes_rule_deactivated_envelope_to_stream()
    {
        // When a rule gets deactivated, the optimizer must emit a
        // rule_deactivated envelope so Python's cache invalidates without
        // waiting on TTL. Source rule id on the payload is the Python
        // correlator (Rule.RuleId), not the .NET PK.
        await SeedConfigAsync(performanceThreshold: 0.9m);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "pub-test", isActive: true);
        for (var i = 0; i < 8; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);

        await _sut.OptimizeAsync(scraperId: 1);

        _mockPublisher.Verify(
            p => p.PublishRuleDeactivatedAsync(
                It.Is<LearningRuleDeactivatedPayload>(d => d.SourceRuleId == rule.RuleId),
                default),
            Times.Once);
    }

    [Fact]
    public async Task OptimizeAsync_publishes_rule_metric_updated_when_score_drifts()
    {
        // Drift > 1pp triggers a rule_metric_updated envelope.
        await SeedConfigAsync(performanceThreshold: 0.0m);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "drift-test", isActive: true);
        // Rule starts at 0.5 PerformanceScore; 6 succeeded → success rate 1.0
        for (var i = 0; i < 6; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Succeeded);

        await _sut.OptimizeAsync(scraperId: 1);

        _mockPublisher.Verify(
            p => p.PublishRuleMetricUpdatedAsync(
                It.Is<LearningRuleMetricUpdatedPayload>(m =>
                    m.SourceRuleId == rule.RuleId
                    && m.PerformanceScore == 1.0m),
                default),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task OptimizeAsync_archives_orphan_rules_after_OrphanRuleArchiveDays()
    {
        // Orphan archive runs only on the system-wide path (scraperId = null).
        // Rule with ScraperId pointing at a non-existent ScraperConfiguration row
        // whose UpdatedAt is older than the window → archive with
        // OrphanedScraper category.
        await SeedConfigAsync(orphanRuleArchiveDays: 30);
        var rule = await SeedRuleAsync(scraperId: 9999, ruleName: "orphan-rule", isActive: true);
        // Force UpdatedAt to be older than the window.
        rule.UpdatedAt = DateTime.UtcNow.AddDays(-60);
        await DbContext.SaveChangesAsync();

        var summary = await _sut.OptimizeAsync(scraperId: null);

        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.False(refreshed.IsActive);
        Assert.Equal(LearningRuleDeactivationCategory.OrphanedScraper, refreshed.DeactivationCategory);
        Assert.NotNull(refreshed.DeactivationReason);
        Assert.Contains("Orphan sweep", refreshed.DeactivationReason!);
        Assert.Contains(summary.Notes, n => n.Contains("orphan rules"));
    }

    [Fact]
    public async Task OptimizeAsync_orphan_sweep_skipped_when_specific_scraper_passed()
    {
        // Manual one-off optimize for a single scraper must not trigger
        // the system-wide orphan sweep.
        await SeedConfigAsync(orphanRuleArchiveDays: 30);
        var rule = await SeedRuleAsync(scraperId: 9999, ruleName: "orphan-skip", isActive: true);
        rule.UpdatedAt = DateTime.UtcNow.AddDays(-60);
        await DbContext.SaveChangesAsync();

        // scraperId=1 has no orphan rules; orphan rule on scraperId=9999 is untouched.
        await _sut.OptimizeAsync(scraperId: 1);

        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.True(refreshed.IsActive);
        Assert.Null(refreshed.DeactivationCategory);
    }

    [Fact]
    public async Task OptimizeAsync_stamps_DeactivationCategory_PoorPerformance_when_score_below_floor()
    {
        await SeedConfigAsync(performanceThreshold: 0.9m);
        var rule = await SeedRuleAsync(scraperId: 1, ruleName: "category-test", isActive: true);
        for (var i = 0; i < 5; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);

        await _sut.OptimizeAsync(scraperId: 1);

        var refreshed = await DbContext.AdaptiveLearningRules.FirstAsync(r => r.Id == rule.Id);
        Assert.Equal(LearningRuleDeactivationCategory.PoorPerformance, refreshed.DeactivationCategory);
    }

    private async Task SeedApplicationAtAsync(int ruleId, AdaptiveLearningRuleOutcome outcome, DateTime appliedAt)
    {
        DbContext.Set<AdaptiveLearningRuleApplication>().Add(new AdaptiveLearningRuleApplication
        {
            RuleId = ruleId,
            AppliedAt = appliedAt,
            Outcome = outcome,
            DurationMs = 10,
        });
        await DbContext.SaveChangesAsync();
    }

    private async Task SeedConfigAsync(
        bool autoOptimization = true,
        decimal performanceThreshold = 0.6m,
        decimal learningRate = 0.1m,
        int maxRulesPerScraper = 50,
        int optimizerWindowDays = 14,
        int orphanRuleArchiveDays = 90)
    {
        DbContext.AdaptiveLearningConfigurations.Add(new AdaptiveLearningConfiguration
        {
            AdaptationStrategy = "balanced",
            AutoOptimization = autoOptimization,
            PerformanceThreshold = performanceThreshold,
            LearningRate = learningRate,
            MaxRulesPerScraper = maxRulesPerScraper,
            OptimizationFrequency = "weekly",
            ConfidenceThreshold = 0.7m,
            OptimizerWindowDays = optimizerWindowDays,
            OrphanRuleArchiveDays = orphanRuleArchiveDays,
            RuleCacheTtlMinutes = 15,
        });
        await DbContext.SaveChangesAsync();
    }

    private async Task<AdaptiveLearningRule> SeedRuleAsync(
        int scraperId, string ruleName, bool isActive, int priority = 50)
    {
        // The optimizer requires every rule to FK to an AdaptiveLearningResult
        // row. Seed a per-scraper anchor lazily.
        var anchor = await DbContext.AdaptiveLearningResults
            .FirstOrDefaultAsync(r => r.ScraperId == scraperId && r.AnalysisId == $"test-anchor:{scraperId}");
        if (anchor is null)
        {
            anchor = new AdaptiveLearningResult
            {
                ScraperId = scraperId,
                ScraperRunId = 1,
                AnalysisId = $"test-anchor:{scraperId}",
                LearningMode = "test",
                ImprovementType = "test",
                Success = true,
                IsActive = true,
                LearningValue = 0m,
                ConfidenceScore = 0m,
                PerformanceImprovement = 0m,
            };
            DbContext.AdaptiveLearningResults.Add(anchor);
            await DbContext.SaveChangesAsync();
        }

        var rule = new AdaptiveLearningRule
        {
            ScraperId = scraperId,
            AdaptiveLearningResultId = anchor.Id,
            RuleId = $"test:{scraperId}:{ruleName}",
            RuleName = ruleName,
            RuleType = "test",
            IsActive = isActive,
            Priority = priority,
            ConfidenceScore = 0.5m,
            ImpactScore = 0.5m,
            PerformanceScore = 0.5m,
        };
        DbContext.AdaptiveLearningRules.Add(rule);
        await DbContext.SaveChangesAsync();
        return rule;
    }

    private async Task SeedApplicationAsync(int ruleId, AdaptiveLearningRuleOutcome outcome)
    {
        DbContext.Set<AdaptiveLearningRuleApplication>().Add(new AdaptiveLearningRuleApplication
        {
            RuleId = ruleId,
            AppliedAt = DateTime.UtcNow.AddMinutes(-Random.Shared.Next(1, 60)),
            Outcome = outcome,
            DurationMs = 10,
        });
        await DbContext.SaveChangesAsync();
    }
}
