namespace SailNexus.DTOs.Boats;

public class ImageDownloadResult
{
    public int SuccessfulDownloads { get; set; }
    public int FailedDownloads { get; set; }
    public int SkippedDownloads { get; set; }
    public List<string> Errors { get; set; } = new();
    public string? MainImagePath { get; set; }
    public TimeSpan Duration { get; set; }
}