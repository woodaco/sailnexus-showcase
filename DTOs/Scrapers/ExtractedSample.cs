namespace SailNexus.DTOs.Scrapers;

public class ExtractedSample
{
    public Dictionary<string, object> Data { get; set; } = new();
    public double QualityScore { get; set; }
    public List<string> Issues { get; set; } = new();
    public DateTime ExtractedAt { get; set; } = DateTime.UtcNow;
}