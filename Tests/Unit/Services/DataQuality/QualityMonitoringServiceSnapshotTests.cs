using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// Tests for snapshot-processing and health-check on
/// <see cref="QualityMonitoringService"/>:
/// <see cref="QualityMonitoringService.ProcessQualitySnapshotAsync"/> producing
/// a retrievable alert via <see cref="QualityMonitoringService.GetActiveAlertsAsync"/>,
/// and <see cref="QualityMonitoringService.PerformHealthCheckAsync"/> reflecting
/// the monitoring state.
/// </summary>
public class QualityMonitoringServiceSnapshotTests
{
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

    private static QualityMetricsSnapshot NewSnapshot(double overallQuality) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Timestamp = DateTime.UtcNow,
        Metrics = new Dictionary<string, double>
        {
            { "OverallQuality", overallQuality }
        },
        Source = "Test"
    };

    #region ProcessQualitySnapshotAsync

    [Fact]
    public async Task ProcessQualitySnapshotAsync_BreachBelowThreshold_ProducesRetrievableAlert()
    {
        // The default rule "Critical Quality Drop" fires when OverallQuality < 60.0
        // with severity "Critical"; GetActiveAlertsAsync surfaces Critical/High only.
        var snapshot = NewSnapshot(overallQuality: 50.0);

        await _sut.ProcessQualitySnapshotAsync(snapshot);

        var alerts = await _sut.GetActiveAlertsAsync();

        Assert.NotEmpty(alerts);
        Assert.Contains(alerts, a =>
            a.RuleName == "Critical Quality Drop"
            && a.Severity == "Critical"
            && a.MetricName == "OverallQuality");
    }

    [Fact]
    public async Task ProcessQualitySnapshotAsync_MediumOnlyBreach_ProducesNoActiveAlert()
    {
        // OverallQuality = 95.0 clears the two Critical/High rules, but
        // Completeness = 50.0 breaches "Low Data Completeness" (Medium). A Medium
        // event IS logged to the queue, yet GetActiveAlertsAsync only surfaces
        // Critical/High — so the breach must not surface as an active alert.
        var snapshot = new QualityMetricsSnapshot
        {
            Id = Guid.NewGuid().ToString(),
            Timestamp = DateTime.UtcNow,
            Metrics = new Dictionary<string, double>
            {
                { "OverallQuality", 95.0 },
                { "Completeness", 50.0 }
            },
            Source = "Test"
        };

        await _sut.ProcessQualitySnapshotAsync(snapshot);

        var alerts = await _sut.GetActiveAlertsAsync();

        Assert.Empty(alerts);
    }

    #endregion

    #region PerformHealthCheckAsync

    [Fact]
    public async Task PerformHealthCheckAsync_NoRecentSnapshots_ReturnsWarning()
    {
        // Fresh service has zero snapshots, so the "Recent Quality Data" sub-check
        // is Warning, which drags OverallStatus to "Warning".
        var result = await _sut.PerformHealthCheckAsync();

        Assert.Equal("Warning", result.OverallStatus);
    }

    [Fact]
    public async Task PerformHealthCheckAsync_AfterRecentSnapshot_ReturnsHealthy()
    {
        // A snapshot with a recent timestamp satisfies "Recent Quality Data",
        // and no sub-check escalates to Warning or Unhealthy, so the overall
        // status becomes "Healthy".
        var snapshot = NewSnapshot(overallQuality: 90.0);
        await _sut.ProcessQualitySnapshotAsync(snapshot);

        var result = await _sut.PerformHealthCheckAsync();

        Assert.Equal("Healthy", result.OverallStatus);
    }

    #endregion
}
