namespace SailNexus.DTOs.Boats;

public class ImageProcessingOptions
{
    public bool GenerateThumbnails { get; set; } = true;
    public bool OptimizeForWeb { get; set; } = true;
    public bool AddWatermark { get; set; } = false;
    public string? WatermarkText { get; set; }
    public int Quality { get; set; } = 85;
    public bool PreserveMetadata { get; set; } = false;
    public string OutputFormat { get; set; } = "webp"; // webp, jpg, png
    public bool GenerateProgressiveJpeg { get; set; } = true;
}