namespace SailNexus.DTOs.Scrapers;

public class ConflictingScraperDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public string CronExpression { get; set; } = string.Empty;
    public int PriorityLevel { get; set; }
    public DateTime EstimatedRunTime { get; set; }
    public int EstimatedDurationMinutes { get; set; }
}