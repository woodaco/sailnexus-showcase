namespace SailNexus.DTOs.Boats;

public class ImageProcessingStatusResponse
{
    public string JobId { get; set; } = string.Empty;
    public int ListingId { get; set; }
    public string Status { get; set; } = string.Empty; // Pending, Processing, Completed, Failed
    public int Progress { get; set; } // Percentage 0-100
    public int TotalItems { get; set; }
    public int TotalImages { get; set; }
    public int ProcessedItems { get; set; }
    public int ProcessedImages { get; set; }
    public int DownloadedImages { get; set; }
    public int FailedItems { get; set; }
    public bool IsFullyProcessed { get; set; }
    public double ProcessingProgress { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public TimeSpan? EstimatedTimeRemaining { get; set; }
    public List<string> RecentErrors { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}