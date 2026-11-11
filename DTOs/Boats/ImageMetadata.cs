namespace SailNexus.DTOs.Boats;

public class ImageMetadata
{
    public int Width { get; set; }
    public int Height { get; set; }
    public string Format { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public bool HasTransparency { get; set; }
}