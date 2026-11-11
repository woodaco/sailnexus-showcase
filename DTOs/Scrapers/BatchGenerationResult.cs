namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of batch template generation operation
/// </summary>
public class BatchGenerationResult
{
    public int TotalUrls { get; set; }
    public List<GeneratedScraperTemplate> SuccessfulTemplates { get; set; } = new();
    public List<string> FailedUrls { get; set; } = new();
    public List<string> SkippedUrls { get; set; } = new();
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public TimeSpan TotalDuration { get; set; }

    public int SuccessCount => SuccessfulTemplates.Count;
    public int FailureCount => FailedUrls.Count;
    public int SkippedCount => SkippedUrls.Count;
    public decimal SuccessRate => TotalUrls > 0 ? (decimal)SuccessCount / TotalUrls : 0m;

    public string Summary => $"Batch generation: {SuccessCount} successful, {FailureCount} failed, {SkippedCount} skipped out of {TotalUrls} total URLs in {TotalDuration:hh\\:mm\\:ss}";
}