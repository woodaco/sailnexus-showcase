using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.AdaptiveLearning;

/// <summary>
/// Unit tests for AdaptiveLearningEventConsumer. Verifies that the four
/// scraper:learning_rules envelope variants persist correctly and that:
/// - rule_proposed is upsert-with-version-bump
/// - rule_applied appends an AdaptiveLearningRuleApplication row + bumps counters
/// - rule_deactivated flips IsActive without losing history
/// - rule_metric_updated patches the right columns and leaves others alone
/// - Unknown SourceRuleId is logged but not fatal
/// </summary>
public class AdaptiveLearningEventConsumerTests : TestBase
{
    private readonly Mock<ISemanticBroadcaster> _mockBroadcaster;
    private readonly Mock<ILogger<AdaptiveLearningEventConsumer>> _mockLogger;
    private readonly AdaptiveLearningEventConsumer _sut;

    public AdaptiveLearningEventConsumerTests()
    {
        _mockBroadcaster = new Mock<ISemanticBroadcaster>();
        _mockLogger = CreateMockLogger<AdaptiveLearningEventConsumer>();
        _sut = new AdaptiveLearningEventConsumer(DbContext, _mockBroadcaster.Object, _mockLogger.Object);
    }

    [Fact]
    public async Task HandleRuleProposedAsync_creates_new_rule_when_SourceRuleId_unseen()
    {
        var envelope = MakeProposedEnvelope("py:1:yachtworld.com:price:strip_currency", 1);

        await _sut.HandleRuleProposedAsync(envelope);

        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal("py:1:yachtworld.com:price:strip_currency", rule.RuleId);
        Assert.Equal(1, rule.RuleVersion);
        Assert.True(rule.IsActive);
        _mockBroadcaster.Verify(b => b.BroadcastLearningRuleCreatedAsync(It.IsAny<object>(), default), Times.Once);
    }

    [Fact]
    public async Task HandleRuleProposedAsync_bumps_RuleVersion_when_conditions_change()
    {
        var first = MakeProposedEnvelope("py:1:yw.com:price:strip", 1, conditions: "[{\"field\":\"raw\"}]");
        await _sut.HandleRuleProposedAsync(first);

        var updated = MakeProposedEnvelope("py:1:yw.com:price:strip", 1, conditions: "[{\"field\":\"normalized\"}]");
        await _sut.HandleRuleProposedAsync(updated);

        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal(2, rule.RuleVersion);
    }

    [Fact]
    public async Task HandleRuleProposedAsync_does_not_bump_version_when_conditions_unchanged()
    {
        var env = MakeProposedEnvelope("py:1:yw.com:price:strip", 1, conditions: "[{\"x\":1}]");
        await _sut.HandleRuleProposedAsync(env);
        await _sut.HandleRuleProposedAsync(env);

        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal(1, rule.RuleVersion);
    }

    [Fact]
    public async Task HandleRuleAppliedAsync_appends_application_and_bumps_counters()
    {
        await _sut.HandleRuleProposedAsync(MakeProposedEnvelope("rule-A", 1));
        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();

        var applied = MakeAppliedEnvelope("rule-A", outcome: "succeeded", scraperRunId: 42);
        await _sut.HandleRuleAppliedAsync(applied);

        var refreshed = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal(1, refreshed.ApplicationCount);
        Assert.Equal(1, refreshed.SuccessCount);
        Assert.NotNull(refreshed.LastAppliedAt);

        var app = await DbContext.Set<AdaptiveLearningRuleApplication>().SingleAsync();
        Assert.Equal(rule.Id, app.RuleId);
        Assert.Equal(AdaptiveLearningRuleOutcome.Succeeded, app.Outcome);
        Assert.Equal(42, app.ScraperRunId);
    }

    [Fact]
    public async Task HandleRuleAppliedAsync_failed_outcome_does_not_bump_success_count()
    {
        await _sut.HandleRuleProposedAsync(MakeProposedEnvelope("rule-B", 2));
        await _sut.HandleRuleAppliedAsync(MakeAppliedEnvelope("rule-B", outcome: "failed"));

        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal(1, rule.ApplicationCount);
        Assert.Equal(0, rule.SuccessCount);
    }

    [Fact]
    public async Task HandleRuleAppliedAsync_unknown_rule_is_logged_not_thrown()
    {
        // Should not throw or persist anything.
        await _sut.HandleRuleAppliedAsync(MakeAppliedEnvelope("nonexistent", outcome: "succeeded"));
        Assert.Empty(await DbContext.AdaptiveLearningRules.ToListAsync());
        Assert.Empty(await DbContext.Set<AdaptiveLearningRuleApplication>().ToListAsync());
    }

    [Fact]
    public async Task HandleRuleDeactivatedAsync_sets_IsActive_false_and_stamps_reason()
    {
        await _sut.HandleRuleProposedAsync(MakeProposedEnvelope("rule-C", 3));

        var envelope = new StreamEnvelope<LearningRuleDeactivatedPayload>(
            Kind: LearningRuleKinds.RuleDeactivated,
            RunId: 0,
            ScraperId: null,
            CorrelationId: "test",
            OccurredAt: DateTime.UtcNow,
            Payload: new LearningRuleDeactivatedPayload
            {
                SourceRuleId = "rule-C",
                Reason = "Optimizer demoted",
            });

        await _sut.HandleRuleDeactivatedAsync(envelope);

        var rule = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.False(rule.IsActive);
        Assert.Equal("Optimizer demoted", rule.DeactivationReason);
        Assert.NotNull(rule.DeactivatedAt);
        _mockBroadcaster.Verify(b => b.BroadcastLearningRuleDeactivatedAsync(rule.Id, "Optimizer demoted", default), Times.Once);
    }

    [Fact]
    public async Task HandleRuleMetricUpdatedAsync_patches_only_provided_fields()
    {
        await _sut.HandleRuleProposedAsync(MakeProposedEnvelope("rule-D", 4));
        var beforeRule = await DbContext.AdaptiveLearningRules.SingleAsync();
        var beforePriority = beforeRule.Priority;

        var envelope = new StreamEnvelope<LearningRuleMetricUpdatedPayload>(
            Kind: LearningRuleKinds.RuleMetricUpdated,
            RunId: 0,
            ScraperId: null,
            CorrelationId: "test",
            OccurredAt: DateTime.UtcNow,
            Payload: new LearningRuleMetricUpdatedPayload
            {
                SourceRuleId = "rule-D",
                ConfidenceScore = 0.95m,
            });

        await _sut.HandleRuleMetricUpdatedAsync(envelope);

        var refreshed = await DbContext.AdaptiveLearningRules.SingleAsync();
        Assert.Equal(0.95m, refreshed.ConfidenceScore);
        Assert.Equal(beforePriority, refreshed.Priority); // not touched
    }

    // ── helpers ─────────────────────────────────────────────────────────

    private static StreamEnvelope<LearningRuleProposedPayload> MakeProposedEnvelope(
        string sourceRuleId, int scraperId, string conditions = "[]")
    {
        return new StreamEnvelope<LearningRuleProposedPayload>(
            Kind: LearningRuleKinds.RuleProposed,
            RunId: 0,
            ScraperId: scraperId,
            CorrelationId: Guid.NewGuid().ToString(),
            OccurredAt: DateTime.UtcNow,
            Payload: new LearningRuleProposedPayload
            {
                ScraperId = scraperId,
                Domain = "test.com",
                FieldName = "price",
                RuleName = "test_rule",
                RuleType = "extraction",
                RuleCategory = "extraction",
                SourceRuleId = sourceRuleId,
                Conditions = JsonDocument.Parse(conditions).RootElement,
                Actions = JsonDocument.Parse("[]").RootElement,
                Priority = 50,
                ConfidenceScore = 0.7m,
                ImpactScore = 0.5m,
            });
    }

    private static StreamEnvelope<LearningRuleAppliedPayload> MakeAppliedEnvelope(
        string sourceRuleId, string outcome, int? scraperRunId = null)
    {
        return new StreamEnvelope<LearningRuleAppliedPayload>(
            Kind: LearningRuleKinds.RuleApplied,
            RunId: scraperRunId ?? 0,
            ScraperId: null,
            CorrelationId: Guid.NewGuid().ToString(),
            OccurredAt: DateTime.UtcNow,
            Payload: new LearningRuleAppliedPayload
            {
                SourceRuleId = sourceRuleId,
                ScraperRunId = scraperRunId,
                Domain = "test.com",
                FieldName = "price",
                Outcome = outcome,
                DurationMs = 5,
            });
    }
}
