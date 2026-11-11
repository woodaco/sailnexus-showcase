namespace SailNexus.DTOs.Analytics;

public class VolatilityPeriod
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public decimal Magnitude { get; set; }
    public string Cause { get; set; } = string.Empty;
}