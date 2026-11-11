namespace SailNexus.DTOs.Boats;

public class ImageDownloadResultResponse
{
    public int DownloadedImages { get; set; }
    public int SkippedImages { get; set; }
    public int FailedImages { get; set; }
    public TimeSpan Duration { get; set; }
}