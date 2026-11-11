namespace SailNexus.DTOs.Boats;

public class ImageStatsResponse
{
    public int TotalImages { get; set; }
    public int ProcessedImages { get; set; }
    public int DownloadedImages { get; set; }
    public int PendingImages { get; set; }
    public int FailedImages { get; set; }
    public int OrphanedImages { get; set; }
    public long TotalImageSizeBytes { get; set; }
    public long TotalSizeBytes { get; set; }
    public double DownloadProgress { get; set; }
    public double ProcessingProgress { get; set; }
    public Dictionary<string, int> ImagesByType { get; set; } = new();
    public Dictionary<string, int> ImagesByStatus { get; set; } = new();
    public DateTime LastUpdated { get; set; }
}