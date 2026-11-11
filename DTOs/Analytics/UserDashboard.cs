using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Search;

namespace SailNexus.DTOs.Analytics;

public class UserDashboard
{
    public UserAnalytics Analytics { get; set; } = new();
    public List<FavoriteBoatDto> RecentFavorites { get; set; } = new();
    public List<SavedSearchSummaryDto> SavedSearches { get; set; } = new();
    public List<RecommendationDto> Recommendations { get; set; } = new();
    public List<SearchActivityDto> SearchActivity { get; set; } = new();
}
