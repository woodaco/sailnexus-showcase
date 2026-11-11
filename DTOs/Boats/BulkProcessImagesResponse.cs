namespace SailNexus.DTOs.Boats;

public class BulkProcessImagesResponse
{
    public string JobId { get; set; } = string.Empty;
    public int TotalListings { get; set; }
    public int ProcessedListings { get; set; }
    public int FailedListings { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<string> Errors { get; set; } = new();
    public Dictionary<string, object> Summary { get; set; } = new();
    public List<ImageProcessingResponse> Results { get; set; } = new();
    public int TotalImagesProcessed { get; set; }
    public int TotalErrors { get; set; }
}