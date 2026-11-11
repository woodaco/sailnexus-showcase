namespace SailNexus.Services.DataQuality;

/// <summary>
/// Quality performance report generation. Aggregates threshold-compliance,
/// trend-analysis, and recommendations into a single periodic report.
/// </summary>
public interface IQualityReportService
{
    /// <summary>
    /// Generate quality performance report
    /// </summary>
    /// <param name="startDate">Report start date</param>
    /// <param name="endDate">Report end date</param>
    /// <returns>Quality performance report</returns>
    Task<QualityPerformanceReport> GeneratePerformanceReport(DateTime startDate, DateTime endDate);
}

// Supporting DTOs for performance reports.

public class QualityPerformanceReport
{
    public DateTime ReportPeriodStart { get; set; }
    public DateTime ReportPeriodEnd { get; set; }
    public DateTime GeneratedAt { get; set; }
    public string ExecutiveSummary { get; set; } = "";
    public List<ReportSection> Sections { get; set; } = new();
}

public class ReportSection
{
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public Dictionary<string, object> Data { get; set; } = new();
}
