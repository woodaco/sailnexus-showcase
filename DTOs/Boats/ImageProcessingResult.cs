namespace SailNexus.DTOs.Boats;

public class ImageProcessingResult
{
    public int ProcessedImages { get; set; }
    public int SkippedImages { get; set; }
    public int FailedImages { get; set; }
    public List<string> Errors { get; set; } = new();
    public Dictionary<string, ProcessedImageSizes> ProcessedFiles { get; set; } = new();
    public TimeSpan Duration { get; set; }
}