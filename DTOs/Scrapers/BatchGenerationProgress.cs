namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Progress tracking for batch template generation
/// </summary>
public class BatchGenerationProgress
{
    public int Completed { get; set; }
    public int Total { get; set; }
    public string CurrentUrl { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }

    public decimal PercentComplete => Total > 0 ? (decimal)Completed / Total * 100 : 0m;
    public int Remaining => Math.Max(0, Total - Completed);

    public string StatusMessage => $"Processing {Completed}/{Total} ({PercentComplete:F1}%) - Current: {CurrentUrl}";
}