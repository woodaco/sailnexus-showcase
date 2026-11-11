using SailNexus.DTOs.Scrapers;

namespace SailNexus.DTOs.Scheduling;

public class ScheduledExecutionDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DateTime ScheduledTime { get; set; }
    public DateTime LocalTime { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public int EstimatedDurationMinutes { get; set; }
    public int PriorityLevel { get; set; }
    public ExecutionStatus Status { get; set; }
    public List<string> Tags { get; set; } = new();
}