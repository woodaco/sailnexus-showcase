using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Repositories.Concrete;
using Xunit;

namespace SailNexus.Tests.Unit.AdaptiveLearning;

/// <summary>
/// Unit tests for the Round 2 perf path. Asserts that:
///   1. Filtering by scraperId uses <c>r.ScraperId == scraperId</c>, NOT
///      the Round 1 <c>r.Id == scraperId</c> bug.
///   2. Aggregation reads from <c>AdaptiveLearningRuleApplications</c>, not
///      the legacy <c>AdaptiveLearningResults</c> string-match join.
///   3. Time window filter respects the <c>from</c> / <c>to</c> bounds.
///   4. Per-rule aggregates match exactly the count + outcome split seeded.
/// </summary>
public class LearningRulesPerformanceTests : TestBase
{
    private readonly AdaptiveLearningRuleRepository _repo;

    public LearningRulesPerformanceTests()
    {
        _repo = new AdaptiveLearningRuleRepository(
            DbContext, CreateMockLogger<AdaptiveLearningRuleRepository>().Object);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_filters_by_ScraperId_not_RuleId()
    {
        // Seed: rule with PK=1 belongs to scraper 99, rule with PK=2 belongs to scraper 1.
        // Round 1 bug filtered by `r.Id == scraperId` so passing scraperId=1
        // returned rule PK=1 (wrong scraper). Round 2 must return rule
        // PK=2 instead.
        var ruleForOtherScraper = await SeedRuleAsync(scraperId: 99, ruleName: "wrong-scraper");
        var ruleForScraper1 = await SeedRuleAsync(scraperId: 1, ruleName: "right-scraper");

        var result = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 1, from: null, to: null,
            includeRulesWithNoApplications: true);

        Assert.Single(result);
        Assert.Equal(ruleForScraper1.Id, result[0].RuleId);
        Assert.Equal(1, result[0].ScraperId);
        Assert.Equal("right-scraper", result[0].RuleName);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_aggregates_from_applications_table()
    {
        // Seed 10 applications for one rule: 7 succeeded, 2 failed, 1 skipped.
        // SuccessRate must be 0.7000 (7/10).
        var rule = await SeedRuleAsync(scraperId: 5, ruleName: "agg-test");
        for (var i = 0; i < 7; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Succeeded);
        for (var i = 0; i < 2; i++) await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed);
        await SeedApplicationAsync(rule.Id, AdaptiveLearningRuleOutcome.Skipped);

        var result = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 5, from: null, to: null,
            includeRulesWithNoApplications: false);

        var perf = Assert.Single(result);
        Assert.Equal(10, perf.ApplicationCount);
        Assert.Equal(7, perf.SuccessCount);
        Assert.Equal(0.7000m, perf.SuccessRate);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_respects_time_window()
    {
        var rule = await SeedRuleAsync(scraperId: 5, ruleName: "window-test");
        // 5 successes inside window (recent), 3 failures outside window (old).
        for (var i = 0; i < 5; i++)
        {
            await SeedApplicationAtAsync(rule.Id, AdaptiveLearningRuleOutcome.Succeeded,
                DateTime.UtcNow.AddHours(-1));
        }
        for (var i = 0; i < 3; i++)
        {
            await SeedApplicationAtAsync(rule.Id, AdaptiveLearningRuleOutcome.Failed,
                DateTime.UtcNow.AddDays(-30));
        }

        var result = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 5,
            from: DateTime.UtcNow.AddDays(-1),
            to: DateTime.UtcNow.AddHours(1),
            includeRulesWithNoApplications: false);

        var perf = Assert.Single(result);
        Assert.Equal(5, perf.ApplicationCount);
        Assert.Equal(5, perf.SuccessCount);
        Assert.Equal(1.0000m, perf.SuccessRate);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_excludes_rules_with_zero_apps_when_flag_false()
    {
        var withApps = await SeedRuleAsync(scraperId: 5, ruleName: "with-apps");
        var noApps = await SeedRuleAsync(scraperId: 5, ruleName: "no-apps");
        await SeedApplicationAsync(withApps.Id, AdaptiveLearningRuleOutcome.Succeeded);

        var excluded = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 5, from: null, to: null,
            includeRulesWithNoApplications: false);
        var included = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 5, from: null, to: null,
            includeRulesWithNoApplications: true);

        Assert.Single(excluded);
        Assert.Equal(withApps.Id, excluded[0].RuleId);
        Assert.Equal(2, included.Count);
        Assert.Contains(included, r => r.RuleId == noApps.Id && r.ApplicationCount == 0);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_returns_empty_when_no_rules_match_scraper()
    {
        await SeedRuleAsync(scraperId: 1, ruleName: "other-scraper");

        var result = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: 999, from: null, to: null);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPerformanceFromApplicationsAsync_returns_all_when_scraperId_null()
    {
        await SeedRuleAsync(scraperId: 1, ruleName: "s1");
        await SeedRuleAsync(scraperId: 2, ruleName: "s2");
        await SeedRuleAsync(scraperId: 3, ruleName: "s3");

        var result = await _repo.GetPerformanceFromApplicationsAsync(
            scraperId: null, from: null, to: null);

        Assert.Equal(3, result.Count);
    }

    private async Task<AdaptiveLearningRule> SeedRuleAsync(int scraperId, string ruleName)
    {
        // Mirror the OptimizerTests anchor pattern — every rule needs an
        // AdaptiveLearningResult parent (legacy schema).
        var anchor = await DbContext.AdaptiveLearningResults
            .FirstOrDefaultAsync(r => r.ScraperId == scraperId && r.AnalysisId == $"perf-anchor:{scraperId}");
        if (anchor is null)
        {
            anchor = new AdaptiveLearningResult
            {
                ScraperId = scraperId,
                AnalysisId = $"perf-anchor:{scraperId}",
                Success = true,
                IsActive = true,
            };
            DbContext.AdaptiveLearningResults.Add(anchor);
            await DbContext.SaveChangesAsync();
        }

        var rule = new AdaptiveLearningRule
        {
            ScraperId = scraperId,
            AdaptiveLearningResultId = anchor.Id,
            RuleId = $"perf:{scraperId}:{ruleName}",
            RuleName = ruleName,
            RuleType = "test",
            IsActive = true,
            Priority = 50,
            ConfidenceScore = 0.5m,
            ImpactScore = 0.5m,
            PerformanceScore = 0.5m,
        };
        DbContext.AdaptiveLearningRules.Add(rule);
        await DbContext.SaveChangesAsync();
        return rule;
    }

    private async Task SeedApplicationAsync(int ruleId, AdaptiveLearningRuleOutcome outcome)
        => await SeedApplicationAtAsync(ruleId, outcome, DateTime.UtcNow);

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
}
