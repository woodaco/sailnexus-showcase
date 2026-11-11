namespace SailNexus.DTOs.Analytics;

public class MarketShiftDto
{
    public string Region { get; set; } = string.Empty;
    public string ShiftType { get; set; } = string.Empty;
    public decimal Magnitude { get; set; }
    public DateTime DetectedAt { get; set; }
    public List<string> AffectedCategories { get; set; } = new();
    public string ExpectedDuration { get; set; } = string.Empty;
}