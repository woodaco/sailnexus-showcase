using System.ComponentModel.DataAnnotations.Schema;
namespace SailNexus.Models.Scrapers;

/// <summary>
/// Real-time scraper statistics
/// </summary>
public class ScraperStatistics
{
    public int Id { get; set; }

    public int ScraperConfigurationId { get; set; }

    public ScraperConfiguration ScraperConfiguration { get; set; } = null!;

    public DateTime Date { get; set; }

    public int TotalRuns { get; set; } = 0;

    public int SuccessfulRuns { get; set; } = 0;

    public int FailedRuns { get; set; } = 0;

    public int TotalItemsScraped { get; set; } = 0;

    public TimeSpan TotalRunTime { get; set; }

    public TimeSpan AverageRunTime { get; set; }

    [NotMapped]
    public double SuccessRate => TotalRuns > 0 ? (double)SuccessfulRuns / TotalRuns * 100 : 0;

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}
