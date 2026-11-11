namespace SailNexus.DTOs.Boats;

public class ImageProcessingResultResponse
{
    public int ProcessedImages { get; set; }
    public int SkippedImages { get; set; }
    public int FailedImages { get; set; }
    public TimeSpan Duration { get; set; }
}