namespace SailNexus.DTOs.Analytics;

public class UserAnalytics
{
    public int TotalFavorites { get; set; }
    public int TotalSavedSearches { get; set; }
    public int TotalPriceAlerts { get; set; }
    public decimal AverageFavoritePrice { get; set; }
    public decimal AverageFavoriteLength { get; set; }
    public Dictionary<string, int> FavoriteMakes { get; set; } = new();
    public decimal EngagementScore { get; set; }
    public List<string> RecentActivity { get; set; } = new();
}