namespace SailNexus.DTOs.Boats;

public class ImageStatistics
{
    public int TotalImages { get; set; }
    public long TotalSizeBytes { get; set; }
    public Dictionary<string, int> ImagesByFormat { get; set; } = new();
}