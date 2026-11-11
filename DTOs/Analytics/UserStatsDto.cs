namespace SailNexus.DTOs.Analytics;

public class UserStatsDto
{
    public int TotalSearches { get; set; }
    public int FavoriteBoats { get; set; }
    public int PriceAlerts { get; set; }
    public int TimeOnPlatform { get; set; }
    public string LastActive { get; set; } = "";
    public DateTime? MemberSince { get; set; }
}