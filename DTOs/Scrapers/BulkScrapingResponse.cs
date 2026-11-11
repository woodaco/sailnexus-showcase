namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Response from bulk boat specifications scraping operation
/// </summary>
public class BulkScrapingResponse
{
    /// <summary>
    /// Whether the bulk operation was successful overall
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Overall message about the bulk operation
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Number of scraping jobs successfully triggered
    /// </summary>
    public int TriggeredJobs { get; set; }

    /// <summary>
    /// List of boat IDs that were successfully processed
    /// </summary>
    public List<int> ProcessedBoatIds { get; set; } = new();

    /// <summary>
    /// List of error messages for failed operations
    /// </summary>
    public List<string> Errors { get; set; } = new();

    /// <summary>
    /// Estimated total duration for all jobs
    /// </summary>
    public TimeSpan? EstimatedTotalDuration { get; set; }

    /// <summary>
    /// When the bulk operation was initiated
    /// </summary>
    public DateTime InitiatedAt { get; set; } = DateTime.UtcNow;
}