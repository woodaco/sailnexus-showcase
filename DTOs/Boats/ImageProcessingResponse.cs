namespace SailNexus.DTOs.Boats;

public class ImageProcessingResponse
{
    public string JobId { get; set; } = string.Empty;
    public int ListingId { get; set; }
    public int TotalImages { get; set; }
    public int ProcessedImages { get; set; }
    public int FailedImages { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<ProcessedImageResult> Results { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public ImageDownloadResultResponse? DownloadResult { get; set; }
    public ImageProcessingResultResponse? ProcessingResult { get; set; }
    public ImageUploadResultResponse? UploadResult { get; set; }
}

public class ProcessedImageResult
{
    public int ListingId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ProcessedAt { get; set; }
}