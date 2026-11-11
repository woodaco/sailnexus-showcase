namespace SailNexus.DTOs.Analytics;

public class PredictiveAnalyticsRequest
{
    public int ListingId { get; set; }
    public int DaysForecast { get; set; } = 30;
    public List<string> WatchedCategories { get; set; } = new();
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
}