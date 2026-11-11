using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scrapers;

public enum ScrapingJobStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}

public class ScrapingJob
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Source { get; set; } // YachtWorld, Boats.com, etc.

    [Required]
    [MaxLength(500)]
    public required string BaseUrl { get; set; }

    public ScrapingJobStatus Status { get; set; } = ScrapingJobStatus.Pending;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime? StartedDate { get; set; }

    public DateTime? CompletedDate { get; set; }

    public TimeSpan? Duration => CompletedDate.HasValue && StartedDate.HasValue ?
        CompletedDate.Value - StartedDate.Value : null;

    // Progress Tracking
    public int TotalPages { get; set; } = 0;

    public int ProcessedPages { get; set; } = 0;

    public int NewListingsFound { get; set; } = 0;

    public int UpdatedListings { get; set; } = 0;

    public int RemovedListings { get; set; } = 0;

    public int ErrorCount { get; set; } = 0;

    // Configuration
    [MaxLength(1000)]
    public string? SearchParameters { get; set; } // JSON of search parameters

    public int MaxPages { get; set; } = 100;

    public int DelayBetweenRequests { get; set; } = 1000; // Milliseconds

    public bool DownloadImages { get; set; } = true;

    public bool UpdateExistingListings { get; set; } = true;

    // Results and Logging
    public string? ErrorMessage { get; set; }

    public string? LogMessages { get; set; } // JSON array of log messages

    [MaxLength(100)]
    public string? RunBy { get; set; } // System, User ID, etc.

    // Performance Metrics
    public int RequestCount { get; set; } = 0;

    public int CacheHits { get; set; } = 0;

    public int CacheMisses { get; set; } = 0;

    public long BytesDownloaded { get; set; } = 0;

    // Next Run Information
    public DateTime? NextScheduledRun { get; set; }

    public bool IsRecurring { get; set; } = false;

    [MaxLength(50)]
    public string? RecurrencePattern { get; set; } // Daily, Hourly, etc.
}
