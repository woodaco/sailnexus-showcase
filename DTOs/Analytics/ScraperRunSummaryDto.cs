namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Summary DTO for scraper runs used in dashboard analytics
/// </summary>
public class ScraperRunSummaryDto
{
    public int Id { get; set; }
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public double? DurationMinutes { get; set; }
    public int ItemsProcessed { get; set; }
    public int ItemsFound { get; set; }
    public int ItemsAdded { get; set; }
    public int ItemsUpdated { get; set; }
    public int ItemsErrored { get; set; }
}
