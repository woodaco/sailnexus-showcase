namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for scraper activity log entries - provides phase-by-phase tracking visibility
/// </summary>
public class ScraperActivityLogDto
{
    public int Id { get; set; }
    public int ScraperRunId { get; set; }
    public int ScraperConfigurationId { get; set; }
    public DateTime Timestamp { get; set; }
    public string Phase { get; set; } = string.Empty;
    public string? PhaseDisplayName { get; set; }
    public string? SubPhase { get; set; }
    public string? SubPhaseDisplayName { get; set; }
    public int ProgressPercentage { get; set; }
    public int PhaseProgress { get; set; }
    public int ItemsFound { get; set; }
    public int ItemsProcessed { get; set; }
    public int ItemsSuccessful { get; set; }
    public int ItemsFailed { get; set; }
    public string? CurrentUrl { get; set; }
    public string? CurrentAction { get; set; }
    public string? CurrentElement { get; set; }
    public long PhaseElapsedMs { get; set; }
    public long? EstimatedRemainingMs { get; set; }
    public long TotalElapsedMs { get; set; }
    public decimal AverageQualityScore { get; set; }
    public decimal ExtractionConfidence { get; set; }
    public int PagesLoaded { get; set; }
    public long BytesDownloaded { get; set; }
    public int RequestsMade { get; set; }
    public int ErrorsEncountered { get; set; }
}

/// <summary>
/// Response wrapper for activity logs endpoint
/// </summary>
public class ScraperActivityLogsResponse
{
    public List<ScraperActivityLogDto> Logs { get; set; } = new();
    public int TotalCount { get; set; }
    public bool HasMore { get; set; }
    public string? Message { get; set; }
}
