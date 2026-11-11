using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// CRUD tests for the monitoring-rule mutation path on
/// <see cref="QualityMonitoringService"/>:
/// <see cref="QualityMonitoringService.AddMonitoringRuleAsync"/> and
/// <see cref="QualityMonitoringService.RemoveMonitoringRuleAsync"/> round-tripping
/// through <see cref="QualityMonitoringService.GetMonitoringStatusAsync"/>.
///
/// The constructor seeds three default rules (via <c>InitializeDefaultRules</c>),
/// so the SUT always starts at a known baseline of three active, enabled rules.
/// </summary>
public class QualityMonitoringServiceRuleTests
{
    /// <summary>Rule count present before any test mutates the service.</summary>
    private const int DefaultRuleCount = 3;

    /// <summary>Names of the rules seeded by <c>InitializeDefaultRules</c>.</summary>
    private static readonly string[] DefaultRuleNames =
    {
        "Critical Quality Drop",
        "High Error Rate",
        "Low Data Completeness"
    };

    private readonly QualityMonitoringService _sut = CreateService();

    private static QualityMonitoringService CreateService()
    {
        var configuration = new ConfigurationBuilder().Build();
        var serviceProvider = new ServiceCollection().BuildServiceProvider();
        return new QualityMonitoringService(
            NullLogger<QualityMonitoringService>.Instance,
            configuration,
            serviceProvider);
    }

    private static QualityMonitoringRule NewRule(string id, string name) => new()
    {
        Id = id,
        Name = name,
        MetricName = "TestMetric",
        Condition = "GreaterThan",
        ThresholdValue = 1.0,
        Severity = "Info",
        Enabled = true
    };

    #region AddMonitoringRuleAsync

    [Fact]
    public async Task AddMonitoringRuleAsync_StatusReflectsTheAddedRule()
    {
        var rule = NewRule("custom-rule", "Custom Rule");

        await _sut.AddMonitoringRuleAsync(rule);

        var status = await _sut.GetMonitoringStatusAsync();

        // The new rule is enabled, so it appears in the enabled-rule list.
        Assert.Contains(rule.Name, status.Configuration.EnabledRules);
        // The active-rule count grows by exactly one over the seeded baseline.
        Assert.Equal(DefaultRuleCount + 1, status.ActiveRules);
    }

    [Fact]
    public async Task AddMonitoringRuleAsync_StillLeavesDefaultsIntact()
    {
        await _sut.AddMonitoringRuleAsync(NewRule("custom-rule", "Custom Rule"));

        var status = await _sut.GetMonitoringStatusAsync();

        foreach (var defaultName in DefaultRuleNames)
        {
            Assert.Contains(defaultName, status.Configuration.EnabledRules);
        }
    }

    #endregion

    #region RemoveMonitoringRuleAsync

    [Fact]
    public async Task RemoveMonitoringRuleAsync_MatchingRule_ReflectsRemovalInStatus()
    {
        var rule = NewRule("custom-rule", "Custom Rule");
        await _sut.AddMonitoringRuleAsync(rule);

        await _sut.RemoveMonitoringRuleAsync(rule.Id);

        var status = await _sut.GetMonitoringStatusAsync();

        // No longer present in the enabled-rule list ...
        Assert.DoesNotContain(rule.Name, status.Configuration.EnabledRules);
        // ... and the count is back to the seeded baseline.
        Assert.Equal(DefaultRuleCount, status.ActiveRules);
    }

    [Fact]
    public async Task RemoveMonitoringRuleAsync_UnknownRuleId_ThrowsArgumentException()
    {
        // The method body's else-branch throws when TryRemove misses, so a
        // ruleId that was never added is NOT an idempotent no-op — it surfaces
        // as an ArgumentException. Pins the actual contract, not an assumption.
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.RemoveMonitoringRuleAsync("never-added-rule-id"));
    }

    #endregion
}
