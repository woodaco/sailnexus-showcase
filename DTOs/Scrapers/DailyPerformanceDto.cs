namespace SailNexus.DTOs.Scrapers;

public class DailyPerformanceDto
{
    public DateTime Date { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public int TotalItems { get; set; }
    public double AverageRunTimeMs { get; set; }
    public double ErrorRate { get; set; }
    public double SuccessRate => TotalRuns > 0 ? (double)SuccessfulRuns / TotalRuns * 100 : 0;
    public double ItemsPerRun => TotalRuns > 0 ? (double)TotalItems / TotalRuns : 0;
}