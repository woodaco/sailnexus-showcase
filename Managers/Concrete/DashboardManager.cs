using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Search;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using SailNexus.Services.Users;
using CommonMarketOverview = SailNexus.DTOs.Common.MarketOverview;

// IDesign Pattern: Manager handles internal orchestration and database operations.
// No external I/O (APIs, messaging, etc.) - that belongs in Services.

namespace SailNexus.Managers.Concrete;

public class DashboardManager : IDashboardManager
{
    private readonly IDashboardRepository _dashboardRepository;
    private readonly IUserRepository _userRepository;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<DashboardManager> _logger;
    private readonly IUserService _userService;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ICacheService _cacheService;

    public DashboardManager(
        IDashboardRepository dashboardRepository,
        IUserRepository userRepository,
        SailboatNexusContext context,
        ILogger<DashboardManager> logger,
        IUserService userService,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ICacheService cacheService)
    {
        _dashboardRepository = dashboardRepository;
        _userRepository = userRepository;
        _context = context;
        _logger = logger;
        _userService = userService;
        _subscriptionEnforcement = subscriptionEnforcement;
        _cacheService = cacheService;
    }

    public async Task<UserDashboard> GetDashboardAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("UserId cannot be null, empty, or whitespace", nameof(userId));
        }

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"dashboard:{userId}",
                async () =>
                {
                    var dashboard = new UserDashboard();
                    dashboard.Analytics = await SafeGetAnalyticsAsync(userId);
                    dashboard.RecentFavorites = await SafeGetFavoritesAsync(userId);
                    dashboard.SavedSearches = await SafeGetSavedSearchesAsync(userId);
                    dashboard.SearchActivity = await SafeGetSearchActivityAsync(userId);
                    dashboard.Recommendations = await SafeGetRecommendationsAsync(userId);
                    return dashboard;
                },
                TimeSpan.FromMinutes(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dashboard for user {UserId}", userId);
            throw new InvalidOperationException($"Failed to retrieve dashboard data for user {userId}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Gets dashboard data for a user.
    /// IDesign Pattern: This method replaces DashboardService.GetDashboardDataAsync.
    /// Aggregates data from repositories without external I/O.
    /// </summary>
    public async Task<DashboardDto> GetDashboardDataAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _cacheService.GetOrSetAsync(
                $"dashboard:data:{userId}",
                async () =>
                {
                    var user = await _userRepository.GetByIdAsync(userId);
                    if (user == null)
                    {
                        _logger.LogWarning("User {UserId} not found when fetching dashboard data", userId);
                        return CreateEmptyDashboard();
                    }

                    var favorites = await _dashboardRepository.GetFavoritesAsync(userId, 1, 50);
                    var savedSearches = await _dashboardRepository.GetSavedSearchesDtoAsync(userId);
                    var searchActivity = await _dashboardRepository.GetSearchActivityAsync(userId, 10);
                    var totalListings = await _dashboardRepository.GetTotalActiveListingsAsync();
                    var avgPrice = await _dashboardRepository.GetAverageListingPriceAsync();
                    var recentListings = await _dashboardRepository.GetRecentListingsAsync(7);

                    var newListingsThisWeek = recentListings.Count(l => l.FirstSeenDate >= DateTime.UtcNow.AddDays(-7));

                    var internalUserId = await _userService.GetUserIdAsync(userId);
                    var activeAlertCount = await _context.AlertSubscriptions
                        .Where(s => s.UserId == internalUserId
                            && s.IsActive
                            && (s.PausedUntil == null || s.PausedUntil <= DateTime.UtcNow))
                        .CountAsync(cancellationToken);

                    return new DashboardDto
                    {
                        Username = user.UserName ?? string.Empty,
                        FavoriteBoats = favorites.Items,

                        UserStats = new UserDashboardStats
                        {
                            TotalFavorites = favorites.TotalCount,
                            ActiveAlerts = activeAlertCount,
                            SavedSearches = savedSearches.Count,
                            ViewsToday = searchActivity.Count(a => a.SearchDate.Date == DateTime.UtcNow.Date)
                        },

                        MarketOverview = new CommonMarketOverview
                        {
                            TotalListings = totalListings,
                            NewListingsThisWeek = newListingsThisWeek,
                            AveragePrice = avgPrice,
                            TrendDirection = DetermineTrendDirection(recentListings)
                        },

                        RecentActivities = MapSearchActivityToRecentActivity(searchActivity),

                        SavedSearchAlerts = savedSearches.Select(s => new SavedSearchAlert
                        {
                            SearchId = s.Id,
                            SearchName = s.Name ?? "Unnamed Search",
                            NewResults = s.ResultCount,
                            LastChecked = s.LastRunDate ?? DateTime.UtcNow
                        }).ToList(),

                        PriceAlerts = new List<PriceAlertSummary>(),

                        SystemStatus = new SystemStatus
                        {
                            Status = "Healthy",
                            LastUpdated = DateTime.UtcNow,
                            Warnings = new List<string>()
                        },

                        GeneratedAt = DateTime.UtcNow
                    };
                },
                TimeSpan.FromMinutes(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching dashboard data for user {UserId}", userId);
            return CreateEmptyDashboard();
        }
    }

    private static DashboardDto CreateEmptyDashboard()
    {
        return new DashboardDto
        {
            Username = string.Empty,
            FavoriteBoats = new List<FavoriteBoatDto>(),
            UserStats = new UserDashboardStats(),
            MarketOverview = new CommonMarketOverview(),
            RecentActivities = new List<RecentActivity>(),
            SavedSearchAlerts = new List<SavedSearchAlert>(),
            PriceAlerts = new List<PriceAlertSummary>(),
            SystemStatus = new SystemStatus
            {
                Status = "Healthy",
                LastUpdated = DateTime.UtcNow,
                Warnings = new List<string>()
            },
            GeneratedAt = DateTime.UtcNow
        };
    }

    private static string DetermineTrendDirection(List<Models.Listings.BoatListing> recentListings)
    {
        if (recentListings.Count < 2)
            return "Stable";

        var orderedByDate = recentListings
            .OrderBy(l => l.FirstSeenDate)
            .ToList();

        var firstHalf = orderedByDate.Take(orderedByDate.Count / 2).ToList();
        var secondHalf = orderedByDate.Skip(orderedByDate.Count / 2).ToList();

        var firstHalfPriced = firstHalf.Where(l => l.Price > 0).ToList();
        var secondHalfPriced = secondHalf.Where(l => l.Price > 0).ToList();

        if (firstHalfPriced.Count == 0 || secondHalfPriced.Count == 0)
            return "Stable";

        var firstHalfAvg = firstHalfPriced.Average(l => l.Price);
        var secondHalfAvg = secondHalfPriced.Average(l => l.Price);

        if (secondHalfAvg > firstHalfAvg * 1.05m)
            return "Up";
        if (secondHalfAvg < firstHalfAvg * 0.95m)
            return "Down";

        return "Stable";
    }

    private static List<RecentActivity> MapSearchActivityToRecentActivity(List<Models.Analytics.SearchActivity> searchActivities)
    {
        return searchActivities.Select(a => new RecentActivity
        {
            ActivityType = "Search",
            Description = $"Searched for: {a.SearchQuery ?? "All boats"}",
            Timestamp = a.SearchDate,
            RelatedUrl = null
        }).ToList();
    }

    private async Task<UserAnalytics> SafeGetAnalyticsAsync(string userId)
    {
        try
        {
            return await _dashboardRepository.GetUserAnalyticsAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SafeGetAnalyticsAsync failed for user {UserId}; returning empty analytics", userId);
            return new UserAnalytics
            {
                TotalFavorites = 0,
                TotalSavedSearches = 0,
                TotalPriceAlerts = 0,
                AverageFavoritePrice = 0,
                AverageFavoriteLength = 0,
                EngagementScore = 0,
                FavoriteMakes = new Dictionary<string, int>(),
                RecentActivity = new List<string>()
            };
        }
    }

    private async Task<List<FavoriteBoatDto>> SafeGetFavoritesAsync(string userId)
    {
        try
        {
            var recentFavorites = await _dashboardRepository.GetRecentFavoritesAsync(userId, 5);
            return recentFavorites.Select(f =>
            {
                var primaryImage = f.BoatListing?.Images?.FirstOrDefault(i => i.IsPrimary)
                    ?? f.BoatListing?.Images?.FirstOrDefault();
                return new FavoriteBoatDto
                {
                    Id = f.Id,
                    BoatId = f.BoatListingId,
                    UserId = userId,
                    Title = f.BoatListing?.Title ?? "Unknown",
                    Make = f.BoatListing?.Make ?? "Unknown",
                    Model = f.BoatListing?.Model ?? "Unknown",
                    Year = f.BoatListing?.Year,
                    Price = f.BoatListing?.Price ?? 0,
                    LengthOverall = f.BoatListing?.LengthOverall,
                    Location = BoatLocationFormatter.Format(f.BoatListing),
                    MainImageUrl = primaryImage?.ContentUrl ?? primaryImage?.Url ?? f.BoatListing?.MainImageUrl,
                    Source = f.BoatListing?.Source,
                    SourceUrl = f.BoatListing?.SourceUrl,
                    CreatedAt = f.CreatedDate
                };
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SafeGetFavoritesAsync failed for user {UserId}; returning empty list", userId);
            return new List<FavoriteBoatDto>();
        }
    }

    private async Task<List<SavedSearchSummaryDto>> SafeGetSavedSearchesAsync(string userId)
    {
        try
        {
            return await _dashboardRepository.GetSavedSearchesDtoAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SafeGetSavedSearchesAsync failed for user {UserId}; returning empty list", userId);
            return new List<SavedSearchSummaryDto>();
        }
    }

    // Alert CRUD + per-alert DTO mapping has moved to AlertSubscriptionManager
    // + /api/alert-subscriptions. The dashboard reads a count from AnalyticsAsync
    // and the frontend's dashboard alerts widget hits the new endpoint directly.

    private async Task<List<SearchActivityDto>> SafeGetSearchActivityAsync(string userId)
    {
        try
        {
            var searchActivity = await _dashboardRepository.GetSearchActivityAsync(userId, 10);
            return searchActivity.Select(s => new SearchActivityDto
            {
                Id = s.Id,
                UserId = s.UserId,
                SearchType = s.SearchType,
                SearchQuery = s.SearchQuery,
                ResultCount = s.ResultCount,
                CreatedAt = s.SearchDate
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SafeGetSearchActivityAsync failed for user {UserId}; returning empty list", userId);
            return new List<SearchActivityDto>();
        }
    }

    private async Task<List<RecommendationDto>> SafeGetRecommendationsAsync(string userId)
    {
        try
        {
            return await GetPersonalizedRecommendationsAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SafeGetRecommendationsAsync failed for user {UserId}; returning empty list", userId);
            return new List<RecommendationDto>();
        }
    }

    public async Task<List<RecommendationDto>> GetPersonalizedRecommendationsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var userFavorites = await _dashboardRepository.GetUserFavoritesWithListingsAsync(userId);

        if (userFavorites.Count == 0)
        {
            return (await _dashboardRepository.GetGeneralSailboatRecommendationsAsync())
                .Select(b => MapToRecommendationDto(b, null))
                .ToList();
        }

        var preferences = AnalyzeUserPreferences(userFavorites);
        var boats = await _dashboardRepository.GetBoatListingsForRecommendationsAsync(preferences, userId);

        return boats.Select(boat => MapToRecommendationDto(boat, preferences)).ToList();
    }


    private UserPreferences AnalyzeUserPreferences(List<UserFavorite> favorites)
    {
        var boats = favorites.Select(f => f.BoatListing).ToList();

        var pricesWithValues = boats.Where(b => b?.Price > 0).Select(b => b!.Price).ToList();
        var minPrice = pricesWithValues.Any() ? pricesWithValues.Min() * 0.8m : 0;
        var maxPrice = pricesWithValues.Any() ? pricesWithValues.Max() * 1.2m : 1000000;

        var lengthsWithValues = boats.Where(b => b?.LengthOverall > 0).Select(b => b!.LengthOverall).ToList();
        var minLength = lengthsWithValues.Any() ? lengthsWithValues.Min() - 5 : 0;
        var maxLength = lengthsWithValues.Any() ? lengthsWithValues.Max() + 5 : 100;

        var yearsWithValues = boats.Where(b => b?.Year.HasValue == true).Select(b => b!.Year!.Value).ToList();
        var minYear = yearsWithValues.Any() ? yearsWithValues.Min() - 5 : 1960;
        var maxYear = yearsWithValues.Any() ? yearsWithValues.Max() + 5 : DateTime.Now.Year;

        return new UserPreferences
        {
            PreferredMakes = boats.Where(b => b != null && !string.IsNullOrEmpty(b.Make))
                .GroupBy(b => b!.Make!)
                .OrderByDescending(g => g.Count())
                .Take(3)
                .Select(g => g.Key)
                .ToList(),
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            MinLength = minLength,
            MaxLength = maxLength,
            PreferredYearRange = System.Text.Json.JsonSerializer.Serialize(new YearRange
            {
                Min = minYear,
                Max = maxYear
            }),
            BluewaterCruising = boats.Any(b => b?.BlueWaterRating?.OverallScore > 7)
        };
    }

    private RecommendationDto MapToRecommendationDto(BoatListing boat, UserPreferences? preferences)
    {
        var primaryImage = boat.Images?.FirstOrDefault(i => i.IsPrimary) ?? boat.Images?.FirstOrDefault();

        // Map images (up to 5, ordered by display order)
        var images = (boat.Images ?? Enumerable.Empty<Models.Listings.ListingImage>())
            .OrderBy(i => i.IsPrimary ? 0 : 1)
            .ThenBy(i => i.DisplayOrder)
            .Take(5)
            .Select(i => new RecommendationImageDto
            {
                Url = i.ContentUrl ?? i.Url,
                AltText = i.AltText,
                IsPrimary = i.IsPrimary,
                DisplayOrder = i.DisplayOrder
            })
            .ToList();

        // Calculate days on market
        int? daysOnMarket = boat.FirstSeenDate != default
            ? (int)(DateTime.UtcNow - boat.FirstSeenDate).TotalDays
            : null;

        // Compute recommendation score based on preference matching
        decimal score = 50; // base score
        var reasons = new List<string>();

        if (preferences != null)
        {
            if (!string.IsNullOrEmpty(boat.Make) && preferences.PreferredMakes.Contains(boat.Make))
            {
                score += 20;
                reasons.Add($"Matches your preferred make ({boat.Make})");
            }

            if (boat.Price >= preferences.MinPrice && boat.Price <= preferences.MaxPrice)
            {
                score += 15;
                reasons.Add("Within your price range");
            }

            if (boat.LengthOverall >= preferences.MinLength && boat.LengthOverall <= preferences.MaxLength)
            {
                score += 10;
                reasons.Add("Fits your preferred size range");
            }
        }

        if (boat.BlueWaterRating?.OverallScore > 7)
        {
            score += 15;
            reasons.Add($"High bluewater rating ({boat.BlueWaterRating.OverallScore:F1}/10)");
        }
        else if (boat.BlueWaterRating?.OverallScore > 5)
        {
            score += 8;
        }

        if (boat.DealScore.HasValue && boat.DealScore.Value > 70)
        {
            score += 10;
            reasons.Add("Great deal score");
        }

        if (!string.IsNullOrEmpty(boat.Condition) &&
            (boat.Condition.Equals("Excellent", StringComparison.OrdinalIgnoreCase) ||
             boat.Condition.Equals("Good", StringComparison.OrdinalIgnoreCase)))
        {
            score += 5;
            reasons.Add($"{boat.Condition} condition");
        }

        if (reasons.Count == 0)
            reasons.Add("Highly rated bluewater cruising sailboat");

        score = Math.Min(score, 100);

        var dto = new RecommendationDto
        {
            // Identity
            BoatId = boat.Id,
            Title = boat.Title,
            Make = boat.Make,
            Model = boat.Model,
            Year = boat.Year,

            // Pricing
            Price = boat.Price,
            PricePerFoot = boat.LengthOverall.HasValue && boat.LengthOverall.Value > 0
                ? Math.Round(boat.Price / boat.LengthOverall.Value, 2)
                : null,

            // Dimensions
            LengthOverall = boat.LengthOverall,
            Beam = boat.Beam,
            Draft = boat.Draft,
            Displacement = boat.Displacement,

            // Location
            City = boat.City,
            State = boat.State,
            Country = boat.Country,
            Location = string.Join(", ", new[] { boat.City, boat.State, boat.Country }.Where(s => !string.IsNullOrEmpty(s))),

            // Specs
            Condition = boat.Condition,
            HullMaterial = boat.HullMaterial,
            RigType = boat.RigType,
            KeelType = boat.KeelType,
            BoatType = boat.BoatType,
            EngineType = boat.EngineType,
            EngineHours = boat.EngineHours,

            // Accommodations
            Berths = boat.Berths,
            Cabins = boat.Cabins,
            Heads = boat.Heads,

            // Images
            MainImageUrl = primaryImage?.ContentUrl ?? primaryImage?.Url ?? boat.MainImageUrl,
            Images = images,

            // Scores
            RecommendationScore = score,
            DealScore = boat.DealScore > 0 ? boat.DealScore : null,
            ConditionScore = boat.ConditionScore > 0 ? boat.ConditionScore : null,
            BlueWaterRating = boat.BlueWaterRating?.OverallScore,
            MarketPosition = boat.MarketPosition?.ToString(),

            // Recommendation context
            RecommendationReasons = reasons,
            RecommendationReason = string.Join(". ", reasons),

            // Source
            Source = boat.Source,
            SourceUrl = boat.SourceUrl,

            // Metadata
            DaysOnMarket = daysOnMarket,
            ImageCount = boat.Images?.Count ?? 0
        };

        return dto;
    }

    public async Task<PagedResult<FavoriteBoatDto>> GetFavoritesAsync(string userId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        return await _dashboardRepository.GetFavoritesAsync(userId, page, pageSize);
    }

    public async Task<UserAnalytics> GetAnalyticsAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _dashboardRepository.GetUserAnalyticsAsync(userId);
    }

    public async Task RecordBoatViewAsync(string aspNetUserId, int boatListingId, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            // Check if the boat listing exists
            var listingExists = await _context.BoatListings.AnyAsync(bl => bl.Id == boatListingId, cancellationToken);
            if (!listingExists)
            {
                throw new ArgumentException($"Boat listing with ID {boatListingId} not found.");
            }

            // Upsert: update ViewedAt if the user already viewed this listing, otherwise create a new record
            var existingView = await _context.UserBoatViews
                .FirstOrDefaultAsync(ubv => ubv.UserId == userId && ubv.BoatListingId == boatListingId, cancellationToken);

            if (existingView != null)
            {
                existingView.ViewedAt = DateTime.UtcNow;
                _context.UserBoatViews.Update(existingView);
            }
            else
            {
                var view = new UserBoatView
                {
                    UserId = userId,
                    BoatListingId = boatListingId,
                    ViewedAt = DateTime.UtcNow
                };
                _context.UserBoatViews.Add(view);
            }

            await _context.SaveChangesAsync(cancellationToken);
            await InvalidateDashboardCacheAsync(aspNetUserId);
            _logger.LogDebug("Recorded boat view for user {UserId}, listing {ListingId}", userId, boatListingId);
        }
        catch (ArgumentException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording boat view for user {AspNetUserId}, listing {ListingId}", aspNetUserId, boatListingId);
            throw new InvalidOperationException($"Failed to record boat view: {ex.Message}", ex);
        }
    }

    public async Task<List<RecentlyViewedBoatDto>> GetRecentViewsAsync(string aspNetUserId, int limit = 5, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _cacheService.GetOrSetAsync(
                $"dashboard:views:{aspNetUserId}:{limit}",
                async () =>
                {
                    var userId = await _userService.GetUserIdAsync(aspNetUserId);

                    var recentViews = await _context.UserBoatViews
                        .Where(ubv => ubv.UserId == userId)
                        .Include(ubv => ubv.BoatListing)
                        .OrderByDescending(ubv => ubv.ViewedAt)
                        .Take(limit)
                        .Select(ubv => new RecentlyViewedBoatDto
                        {
                            Id = ubv.Id,
                            BoatListingId = ubv.BoatListingId,
                            BoatName = ubv.BoatListing != null ? ubv.BoatListing.Title : "Unknown",
                            Make = ubv.BoatListing != null ? ubv.BoatListing.Make : null,
                            Model = ubv.BoatListing != null ? ubv.BoatListing.Model : null,
                            Price = ubv.BoatListing != null ? ubv.BoatListing.Price : 0,
                            ImageUrl = ubv.BoatListing != null ? ubv.BoatListing.MainImageUrl : null,
                            ViewedAt = ubv.ViewedAt
                        })
                        .ToListAsync(cancellationToken);

                    return recentViews;
                },
                TimeSpan.FromMinutes(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent views for user {AspNetUserId}", aspNetUserId);
            return new List<RecentlyViewedBoatDto>();
        }
    }

    public async Task<DashboardActivityResponse> GetActivityTimelineAsync(string aspNetUserId, int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _cacheService.GetOrSetAsync(
                $"dashboard:timeline:{aspNetUserId}:{limit}",
                async () =>
                {
                    var userId = await _userService.GetUserIdAsync(aspNetUserId);

                    var viewActivities = await _context.UserBoatViews
                        .Where(ubv => ubv.UserId == userId)
                        .OrderByDescending(ubv => ubv.ViewedAt)
                        .Take(limit)
                        .Include(ubv => ubv.BoatListing)
                        .Select(ubv => new ActivityTimelineItemDto
                        {
                            Type = ActivityTimelineType.BoatViewed,
                            Title = "Viewed a listing",
                            Description = ubv.BoatListing != null
                                ? $"Viewed {ubv.BoatListing.Title}"
                                : "Viewed a boat listing",
                            Timestamp = ubv.ViewedAt,
                            RelatedEntityId = ubv.BoatListingId
                        })
                        .ToListAsync(cancellationToken);

                    var favoriteActivities = await _context.UserFavorites
                        .Where(uf => uf.UserId == userId)
                        .OrderByDescending(uf => uf.CreatedDate)
                        .Take(limit)
                        .Include(uf => uf.BoatListing)
                        .Select(uf => new ActivityTimelineItemDto
                        {
                            Type = ActivityTimelineType.Favorited,
                            Title = "Favorited a listing",
                            Description = uf.BoatListing != null
                                ? $"Added {uf.BoatListing.Title} to favorites"
                                : "Added a boat to favorites",
                            Timestamp = uf.CreatedDate,
                            RelatedEntityId = uf.BoatListingId
                        })
                        .ToListAsync(cancellationToken);

                    var savedSearchActivities = await _context.SavedSearches
                        .Where(ss => ss.UserId == userId)
                        .OrderByDescending(ss => ss.CreatedDate)
                        .Take(limit)
                        .Select(ss => new ActivityTimelineItemDto
                        {
                            Type = ActivityTimelineType.SearchCreated,
                            Title = "Created a saved search",
                            Description = $"Saved search: {ss.Name}",
                            Timestamp = ss.CreatedDate,
                            RelatedEntityId = ss.Id
                        })
                        .ToListAsync(cancellationToken);

                    var alertActivities = await _context.AlertSubscriptions
                        .Where(s => s.UserId == userId)
                        .OrderByDescending(s => s.CreatedAt)
                        .Take(limit)
                        .Select(s => new ActivityTimelineItemDto
                        {
                            Type = ActivityTimelineType.AlertSet,
                            Title = "Set an alert subscription",
                            Description = s.Name ?? $"{s.Kind} subscription",
                            Timestamp = s.CreatedAt,
                            RelatedEntityId = s.Id
                        })
                        .ToListAsync(cancellationToken);

                    var allActivities = viewActivities
                        .Concat(favoriteActivities)
                        .Concat(savedSearchActivities)
                        .Concat(alertActivities)
                        .OrderByDescending(a => a.Timestamp)
                        .Take(limit)
                        .ToList();

                    return new DashboardActivityResponse
                    {
                        Items = allActivities,
                        TotalCount = allActivities.Count
                    };
                },
                TimeSpan.FromMinutes(5));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting activity timeline for user {AspNetUserId}", aspNetUserId);
            return new DashboardActivityResponse
            {
                Items = new List<ActivityTimelineItemDto>(),
                TotalCount = 0
            };
        }
    }

    private async Task InvalidateDashboardCacheAsync(string userId)
    {
        await _cacheService.RemoveByPatternAsync($"dashboard:*{userId}*");
    }
}
