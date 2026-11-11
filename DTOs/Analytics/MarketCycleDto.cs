namespace SailNexus.DTOs.Analytics;

public class MarketCycleDto
{
    public string CyclePhase { get; set; } = string.Empty;
    public int DurationDays { get; set; }
    public decimal Amplitude { get; set; }
    public DateTime NextPeakEstimate { get; set; }
    public DateTime NextTroughEstimate { get; set; }
    public string Type { get; set; } = string.Empty;
}