using SailNexus.DTOs.Boats;

namespace SailNexus.DTOs.Common;

public class DashboardDto
{
    public string Username { get; set; } = string.Empty;
    public List<FavoriteBoatDto> FavoriteBoats { get; set; } = new();
    public UserDashboardStats UserStats { get; set; } = new();
    public MarketOverview MarketOverview { get; set; } = new();
    public List<RecentActivity> RecentActivities { get; set; } = new();
    public List<SavedSearchAlert> SavedSearchAlerts { get; set; } = new();
    public List<PriceAlertSummary> PriceAlerts { get; set; } = new();
    public SystemStatus SystemStatus { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}

public class UserDashboardStats
{
    public int TotalFavorites { get; set; }
    public int ActiveAlerts { get; set; }
    public int SavedSearches { get; set; }
    public int ViewsToday { get; set; }
}

public class MarketOverview
{
    public int TotalListings { get; set; }
    public int NewListingsThisWeek { get; set; }
    public decimal AveragePrice { get; set; }
    public string TrendDirection { get; set; } = string.Empty;
}

public class RecentActivity
{
    public string ActivityType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string? RelatedUrl { get; set; }
}

public class SavedSearchAlert
{
    public int SearchId { get; set; }
    public string SearchName { get; set; } = string.Empty;
    public int NewResults { get; set; }
    public DateTime LastChecked { get; set; }
}

public class PriceAlertSummary
{
    public int AlertId { get; set; }
    public string BoatTitle { get; set; } = string.Empty;
    public decimal CurrentPrice { get; set; }
    public decimal TargetPrice { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class SystemStatus
{
    public string Status { get; set; } = "Healthy";
    public DateTime LastUpdated { get; set; }
    public List<string> Warnings { get; set; } = new();
}