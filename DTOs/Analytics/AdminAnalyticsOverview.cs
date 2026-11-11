namespace SailNexus.DTOs.Analytics;

public class AdminAnalyticsOverview
{
    public int TotalScrapers { get; set; }
    public int ActiveScrapers { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public double SuccessRate { get; set; }
    public int TotalItemsToday { get; set; }
    public int ItemsThisWeek { get; set; }
    public int RecentErrors { get; set; }

    public int TotalListings { get; set; }
    public int NewListingsToday { get; set; }
    public string SystemHealth { get; set; } = "";
    public double Uptime { get; set; } = 0;
    public double DataQualityScore { get; set; }

    // Dashboard-specific metrics
    public int TotalItemsProcessed { get; set; }
    public double AvgResponseTimeSeconds { get; set; }
    public int RunningScrapers { get; set; }
    public int ItemsYesterday { get; set; }
    public double SuccessRateLastWeek { get; set; }
    public int AlertsLastHour { get; set; }
}