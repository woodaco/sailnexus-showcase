#nullable enable
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Integration.AdaptiveLearning;

/// <summary>
/// End-to-end integration test for the adaptive-learning round-trip
/// (Python publish → .NET consume → optimizer recompute → .NET republish
/// for Python cache invalidation). Runs against an in-memory SailboatNexus
/// context — proves the wiring between consumer, persistence, optimizer,
/// and republishing publisher without standing up real Redis. The real-
/// Redis flavor lives in the E2E suite.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class RuleLifecycleRoundtripTests : IAsyncLifetime
{
    private SailboatNexusContext _db = null!;
    private Mock<ISemanticBroadcaster> _broadcaster = null!;
    private Mock<ILearningRulePublisher> _publisher = null!;
    private AdaptiveLearningEventConsumer _consumer = null!;
    private AdaptiveLearningOptimizer _optimizer = null!;

    public Task InitializeAsync()
    {
        var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"al_roundtrip_{Guid.NewGuid():N}")
            .Options;
        _db = new SailboatNexusContext(opts);
        _db.Database.EnsureCreated();

        _broadcaster = new Mock<ISemanticBroadcaster>();
        _publisher = new Mock<ILearningRulePublisher>();

        _consumer = new AdaptiveLearningEventConsumer(
            _db, _broadcaster.Object, NullLogger<AdaptiveLearningEventConsumer>.Instance);
        _optimizer = new AdaptiveLearningOptimizer(
            _db, _broadcaster.Object, _publisher.Object,
            NullLogger<AdaptiveLearningOptimizer>.Instance);

        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _db.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Full_lifecycle_materializes_rule_records_applications_optimizes_and_publishes_back()
    {
        // 1. Seed configuration with a tight window so the test is fast.
        _db.AdaptiveLearningConfigurations.Add(new AdaptiveLearningConfiguration
        {
            AdaptationStrategy = "balanced",
            AutoOptimization = true,
            PerformanceThreshold = 0.9m, // ≥90% required to stay active
            LearningRate = 0.1m,
            MaxRulesPerScraper = 50,
            OptimizationFrequency = "weekly",
            ConfidenceThreshold = 0.7m,
            OptimizerWindowDays = 30,
            OrphanRuleArchiveDays = 90,
            RuleCacheTtlMinutes = 15,
        });
        await _db.SaveChangesAsync();

        // 2. Python publishes a rule_proposed envelope. .NET materializes
        //    an AdaptiveLearningRule row.
        var proposed = MakeEnvelope("rule_proposed", new LearningRuleProposedPayload
        {
            ScraperId = 42,
            Domain = "example.com",
            FieldName = "price",
            RuleName = "py-derived-price-validator",
            RuleType = "VALIDATION",
            RuleCategory = "extraction",
            SourceRuleId = "py:42:example.com:price:validator-v1",
            Priority = 60,
            ConfidenceScore = 0.75m,
            ImpactScore = 0.5m,
        });
        await _consumer.HandleRuleProposedAsync(proposed);

        var rule = await _db.AdaptiveLearningRules.SingleAsync();
        Assert.Equal("py:42:example.com:price:validator-v1", rule.RuleId);
        Assert.Equal(42, rule.ScraperId);
        Assert.True(rule.IsActive);

        // 3. Python publishes 5 rule_applied envelopes — all failed.
        for (var i = 0; i < 5; i++)
        {
            var applied = MakeEnvelope("rule_applied", new LearningRuleAppliedPayload
            {
                SourceRuleId = rule.RuleId,
                ScraperRunId = 100 + i,
                Domain = "example.com",
                FieldName = "price",
                Outcome = "failed",
                FailureReason = "no_match",
                DurationMs = 12,
            });
            await _consumer.HandleRuleAppliedAsync(applied);
        }

        var applications = await _db.AdaptiveLearningRuleApplications
            .Where(a => a.RuleId == rule.Id).ToListAsync();
        Assert.Equal(5, applications.Count);
        Assert.All(applications, a => Assert.Equal(AdaptiveLearningRuleOutcome.Failed, a.Outcome));

        // 4. Admin clicks Optimize for this scraper. Optimizer reads from
        //    AdaptiveLearningRuleApplications, sees 0% success rate over 5
        //    applications, deactivates the rule, publishes rule_deactivated
        //    + rule_metric_updated envelopes back into the stream.
        var summary = await _optimizer.OptimizeAsync(scraperId: 42);

        Assert.Equal(1, summary.RulesDeactivated);
        var refreshed = await _db.AdaptiveLearningRules.SingleAsync();
        Assert.False(refreshed.IsActive);
        Assert.Equal(LearningRuleDeactivationCategory.PoorPerformance, refreshed.DeactivationCategory);

        // 5. Optimizer published a rule_deactivated envelope back to the
        //    stream so Python's AdaptiveRulesCache invalidates without
        //    waiting on TTL.
        _publisher.Verify(
            p => p.PublishRuleDeactivatedAsync(
                It.Is<LearningRuleDeactivatedPayload>(d => d.SourceRuleId == rule.RuleId),
                It.IsAny<CancellationToken>()),
            Times.Once);

        // 6. Broadcaster fired the SignalR deactivation event so admin UIs
        //    update without a full reload.
        _broadcaster.Verify(
            b => b.BroadcastLearningRuleDeactivatedAsync(rule.Id, It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    private static StreamEnvelope<TPayload> MakeEnvelope<TPayload>(string kind, TPayload payload)
        where TPayload : notnull
    {
        return new StreamEnvelope<TPayload>(
            Kind: kind,
            RunId: 0,
            ScraperId: 42,
            CorrelationId: Guid.NewGuid().ToString(),
            OccurredAt: DateTime.UtcNow,
            Payload: payload);
    }
}
