namespace SailNexus.DTOs.Analytics;

public class ScrapingMetricsDto
{
    public int ActiveScrapers { get; set; }

    public int TotalRunsToday { get; set; }

    public int TotalItemsScraped { get; set; }

    public double SuccessRate { get; set; }

    public double AverageRunTime { get; set; }

    public List<ScrapingErrorDto> RecentErrors { get; set; } = new();
}

public class ScrapingErrorDto
{
    public string ScraperName { get; set; } = string.Empty;

    public string ErrorMessage { get; set; } = string.Empty;

    public string Timestamp { get; set; } = string.Empty;
}
