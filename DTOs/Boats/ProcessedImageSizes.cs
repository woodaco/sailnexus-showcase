namespace SailNexus.DTOs.Boats;

public class ProcessedImageSizes
{
    public string? Thumbnail { get; set; }    // 150x150
    public string? Small { get; set; }        // 300x300
    public string? Medium { get; set; }       // 600x600
    public string? Large { get; set; }        // 1200x1200
    public string? Original { get; set; }     // Optimized original
}