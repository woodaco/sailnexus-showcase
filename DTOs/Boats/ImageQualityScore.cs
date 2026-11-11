namespace SailNexus.DTOs.Boats;

public class ImageQualityScore
{
    public int OverallScore { get; set; }
    public int Sharpness { get; set; }
    public int Brightness { get; set; }
    public int Contrast { get; set; }
    public int ColorBalance { get; set; }
    public List<string> Recommendations { get; set; } = new();
}