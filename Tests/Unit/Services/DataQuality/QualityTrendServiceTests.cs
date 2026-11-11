using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// Unit tests for QualityTrendService.AnalyzeQualityTrends (trend direction/empty)
/// and QualityTrendService.GetAlertConfiguration (default configuration).
/// </summary>
public class QualityTrendServiceTests
{
    private readonly Mock<ILogger<QualityTrendService>> _mockLogger;

    public QualityTrendServiceTests()
    {
        _mockLogger = new Mock<ILogger<QualityTrendService>>();
    }

    private QualityTrendService CreateService(IConfiguration? configuration = null)
    {
        return new QualityTrendService(
            _mockLogger.Object,
            configuration ?? new ConfigurationBuilder().Build());
    }

    [Fact]
    public async Task AnalyzeQualityTrends_WithEmptySnapshots_ShouldThrowArgumentException()
    {
        // Arrange
        var service = CreateService();
        var snapshots = new List<QualityMetricsSnapshot>();

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => service.AnalyzeQualityTrends(snapshots));

        // Assert
        Assert.Contains("No snapshots provided", exception.Message);
    }

    [Fact]
    public async Task AnalyzeQualityTrends_WithTwoIncreasingPoints_ShouldReportImprovingDirection()
    {
        // Arrange
        var service = CreateService();
        var snapshots = new List<QualityMetricsSnapshot>
        {
            new()
            {
                Timestamp = new DateTime(2025, 1, 1),
                Metrics = new Dictionary<string, double> { ["OverallQuality"] = 80.0 }
            },
            new()
            {
                Timestamp = new DateTime(2025, 2, 1),
                Metrics = new Dictionary<string, double> { ["OverallQuality"] = 95.0 }
            }
        };

        // Act
        var analysis = await service.AnalyzeQualityTrends(snapshots);

        // Assert
        Assert.Equal(2, analysis.SnapshotsAnalyzed);
        Assert.True(analysis.MetricTrends.ContainsKey("OverallQuality"));
        var trend = analysis.MetricTrends["OverallQuality"];
        Assert.Equal(80.0, trend.StartValue);
        Assert.Equal(95.0, trend.EndValue);
        Assert.Equal(15.0, trend.Change, precision: 6);
        Assert.Equal("Improving", trend.Direction);
    }

    [Fact]
    public async Task AnalyzeQualityTrends_WithTwoDecreasingPoints_ShouldReportDecliningDirection()
    {
        // Arrange
        var service = CreateService();
        var snapshots = new List<QualityMetricsSnapshot>
        {
            new()
            {
                Timestamp = new DateTime(2025, 1, 1),
                Metrics = new Dictionary<string, double> { ["OverallQuality"] = 95.0 }
            },
            new()
            {
                Timestamp = new DateTime(2025, 2, 1),
                Metrics = new Dictionary<string, double> { ["OverallQuality"] = 80.0 }
            }
        };

        // Act
        var analysis = await service.AnalyzeQualityTrends(snapshots);

        // Assert
        var trend = analysis.MetricTrends["OverallQuality"];
        Assert.Equal(95.0, trend.StartValue);
        Assert.Equal(80.0, trend.EndValue);
        Assert.Equal(-15.0, trend.Change, precision: 6);
        Assert.Equal("Declining", trend.Direction);
    }

    [Fact]
    public async Task AnalyzeQualityTrends_WithSinglePoint_ShouldNotComputeTrend()
    {
        // Arrange: below MinTrendSampleSize (2), so no trend entry is produced.
        var service = CreateService();
        var snapshots = new List<QualityMetricsSnapshot>
        {
            new()
            {
                Timestamp = new DateTime(2025, 1, 1),
                Metrics = new Dictionary<string, double> { ["OverallQuality"] = 80.0 }
            }
        };

        // Act
        var analysis = await service.AnalyzeQualityTrends(snapshots);

        // Assert
        Assert.Equal(1, analysis.SnapshotsAnalyzed);
        Assert.False(analysis.MetricTrends.ContainsKey("OverallQuality"));
    }

    [Fact]
    public async Task GetAlertConfiguration_WithDefaultConfiguration_ShouldReturnEnabledDefaults()
    {
        // Arrange
        var service = CreateService();

        // Act
        var config = await service.GetAlertConfiguration();

        // Assert
        Assert.True(config.Enabled);
        Assert.NotEmpty(config.AlertRules);
        Assert.True(config.NotificationSettings.EmailEnabled);
        Assert.Empty(config.NotificationSettings.EmailRecipients);
        Assert.False(config.NotificationSettings.SlackEnabled);
    }
}
