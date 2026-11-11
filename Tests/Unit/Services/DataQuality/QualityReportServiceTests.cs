using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Services.DataQuality;

/// <summary>
/// Unit tests for QualityReportService.GeneratePerformanceReport.
/// </summary>
public class QualityReportServiceTests
{
    private readonly Mock<ILogger<QualityReportService>> _mockLogger;

    public QualityReportServiceTests()
    {
        _mockLogger = new Mock<ILogger<QualityReportService>>();
    }

    private QualityReportService CreateService()
    {
        return new QualityReportService(_mockLogger.Object);
    }

    [Fact]
    public async Task GeneratePerformanceReport_WithValidDates_ShouldReturnReportWithEchoedDateRange()
    {
        // Arrange
        var startDate = new DateTime(2025, 1, 1);
        var endDate = new DateTime(2025, 3, 31);
        var service = CreateService();

        // Act
        var report = await service.GeneratePerformanceReport(startDate, endDate);

        // Assert
        Assert.Equal(startDate, report.ReportPeriodStart);
        Assert.Equal(endDate, report.ReportPeriodEnd);
        Assert.True(report.GeneratedAt <= DateTime.UtcNow, "GeneratedAt should be <= now");
        Assert.NotEmpty(report.ExecutiveSummary);
        Assert.Equal(4, report.Sections.Count);
    }

    [Fact]
    public async Task GeneratePerformanceReport_WithReverseDates_ShouldReturnReportWithEmptySectionData()
    {
        // Arrange
        var startDate = new DateTime(2025, 12, 31);
        var endDate = new DateTime(2025, 1, 1);
        var service = CreateService();

        // Act
        var report = await service.GeneratePerformanceReport(startDate, endDate);

        // Assert
        Assert.Equal(startDate, report.ReportPeriodStart);
        Assert.Equal(endDate, report.ReportPeriodEnd);
        Assert.Equal(4, report.Sections.Count);

        // All four section stubs return empty Data dictionaries.
        foreach (var section in report.Sections)
        {
            Assert.Empty(section.Data);
        }
    }

    [Fact]
    public async Task GeneratePerformanceReport_WithSameDates_ShouldReturnReportWithCorrectRange()
    {
        // Arrange
        var date = new DateTime(2025, 6, 15);
        var service = CreateService();

        // Act
        var report = await service.GeneratePerformanceReport(date, date);

        // Assert
        Assert.Equal(date, report.ReportPeriodStart);
        Assert.Equal(date, report.ReportPeriodEnd);
        Assert.Equal(4, report.Sections.Count);
    }

    [Fact]
    public async Task GeneratePerformanceReport_ReturnsCorrectSectionTitles()
    {
        // Arrange
        var service = CreateService();

        // Act
        var report = await service.GeneratePerformanceReport(
            new DateTime(2025, 1, 1),
            new DateTime(2025, 12, 31));

        // Assert
        var expectedTitles = new[]
        {
            "Quality Overview",
            "Threshold Compliance",
            "Trend Analysis",
            "Recommendations"
        };

        for (int i = 0; i < expectedTitles.Length; i++)
        {
            Assert.Equal(expectedTitles[i], report.Sections[i].Title);
        }
    }
}
