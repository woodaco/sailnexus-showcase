using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Enhanced scraper run DTO with structured duration
/// </summary>
public class ScraperRunDto
{
    public int Id { get; set; }
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string Status { get; set; } = "";
    public int ItemsFound { get; set; }
    public int ItemsProcessed { get; set; }
    public int ItemsAdded { get; set; }
    public int ItemsUpdated { get; set; }
    public int ItemsSkipped { get; set; }
    public int ItemsErrored { get; set; }
    public string? ErrorMessage { get; set; }
    public DurationDto? Duration { get; set; }
    public int HttpRequests { get; set; }
    public int HttpErrors { get; set; }
    public long BytesDownloaded { get; set; }
    public double AverageResponseTime { get; set; }

    public List<string> Errors { get; set; } = new();
    public string? LogOutput { get; set; }
}