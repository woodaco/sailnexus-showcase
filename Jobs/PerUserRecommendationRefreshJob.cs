using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Services;

namespace SailNexus.Jobs;

/// <summary>
/// Background job for refreshing recommendations for individual users.
/// Handles:
/// - Periodic refresh for active users
/// - New listings notification for users with matching preferences
/// - Preference-based recommendation regeneration
/// - SignalR notifications when new recommendations are available
/// </summary>
public class PerUserRecommendationRefreshJob
{
    private readonly SailboatNexusContext _dbContext;
    // T-0688: hits personalized refresh + similar-boats + trending feeds —
    // takes the three narrow surfaces that cover those paths.
    private readonly IPersonalizedRecommendationManager _personalized;
    private readonly IBoatSimilarityManager _similarity;
    private readonly IRecommendationPersistenceService _persistenceService;
    private readonly IHubContext<RecommendationHub> _hubContext;
    private readonly ILogger<PerUserRecommendationRefreshJob> _logger;

    public PerUserRecommendationRefreshJob(
        SailboatNexusContext dbContext,
        IPersonalizedRecommendationManager personalized,
        IBoatSimilarityManager similarity,
        IRecommendationPersistenceService persistenceService,
        IHubContext<RecommendationHub> hubContext,
        ILogger<PerUserRecommendationRefreshJob> logger)
    {
        _dbContext = dbContext;
        _personalized = personalized;
        _similarity = similarity;
        _persistenceService = persistenceService;
        _hubContext = hubContext;
        _logger = logger;
    }

    /// <summary>
    /// Refresh recommendations for all active users.
    /// Runs daily to keep recommendations fresh.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 900 })]
    [Queue("recommendations")]
    public async Task RefreshForActiveUsersAsync()
    {
        _logger.LogInformation("Starting per-user recommendation refresh for active users");

        try
        {
            // Get users who have been active in the last 7 days
            var activeUsers = await _dbContext.Users
                .Where(u => u.LastLoginDate >= DateTime.UtcNow.AddDays(-7))
                .Select(u => new
                {
                    u.Id,
                    u.AspNetUserId,
                    u.Email,
                    u.LastLoginDate
                })
                .ToListAsync();

            _logger.LogInformation("Found {Count} active users for recommendation refresh", activeUsers.Count);

            var successCount = 0;
            var failCount = 0;

            // Use bounded parallelism to process users concurrently (up to 5 at a time)
            // instead of sequentially, significantly reducing total processing time
            const int maxDegreeOfParallelism = 5;
            var semaphore = new SemaphoreSlim(maxDegreeOfParallelism);

            var tasks = activeUsers.Select(async user =>
            {
                await semaphore.WaitAsync();
                try
                {
                    var request = new RecommendationRequest
                    {
                        Count = 20
                    };

                    var recommendations = await _personalized
                        .GetPersonalizedRecommendationsAsync(user.AspNetUserId, request);

                    if (recommendations.Recommendations.Any())
                    {
                        await _persistenceService.SaveRecommendationResultAsync(
                            user.AspNetUserId,
                            recommendations,
                            "personalized",
                            "buyer");

                        await _hubContext.Clients.Group($"user-{user.AspNetUserId}")
                            .SendAsync(SignalRMethods.Recommendation.NewRecommendationsAvailable, new
                            {
                                count = recommendations.Recommendations.Count,
                                message = $"We found {recommendations.Recommendations.Count} boats you might like!",
                                timestamp = DateTime.UtcNow
                            });

                        Interlocked.Increment(ref successCount);
                        _logger.LogDebug("Refreshed {Count} recommendations for user {UserId}",
                            recommendations.Recommendations.Count, user.Id);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to refresh recommendations for user {UserId}", user.Id);
                    Interlocked.Increment(ref failCount);
                }
                finally
                {
                    semaphore.Release();
                }
            }).ToList();

            await Task.WhenAll(tasks);

            var failedTasks = tasks.Where(t => t.IsFaulted).ToList();
            if (failedTasks.Count > tasks.Count / 2 && tasks.Count > 0)
                throw new AggregateException(
                    $"Majority of recommendation refresh tasks failed ({failedTasks.Count}/{tasks.Count})",
                    failedTasks.Select(t => t.Exception!));

            _logger.LogInformation(
                "Completed per-user refresh: {Success} succeeded, {Failed} failed out of {Total} users",
                successCount, failCount, activeUsers.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh recommendations for active users");
            throw;
        }
    }

    /// <summary>
    /// Refresh recommendations for a specific user.
    /// Called on-demand when user activity is detected.
    /// </summary>
    [Queue("recommendations")]
    public async Task RefreshForUserAsync(string aspNetUserId)
    {
        _logger.LogDebug("Refreshing recommendations for user {UserId}", aspNetUserId);

        try
        {
            var request = new RecommendationRequest
            {
                Count = 20
            };

            var recommendations = await _personalized
                .GetPersonalizedRecommendationsAsync(aspNetUserId, request);

            if (recommendations.Recommendations.Any())
            {
                await _persistenceService.SaveRecommendationResultAsync(
                    aspNetUserId,
                    recommendations,
                    "personalized",
                    "buyer");

                await _hubContext.Clients.Group($"user-{aspNetUserId}")
                    .SendAsync(SignalRMethods.Recommendation.NewRecommendationsAvailable, new
                    {
                        count = recommendations.Recommendations.Count,
                        message = $"Fresh recommendations just for you!",
                        timestamp = DateTime.UtcNow
                    });

                _logger.LogDebug("Refreshed {Count} recommendations for user {UserId}",
                    recommendations.Recommendations.Count, aspNetUserId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh recommendations for user {UserId}", aspNetUserId);
        }
    }

    /// <summary>
    /// Process new listings and notify users with matching preferences.
    /// Runs every 4 hours to catch new boats.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300 })]
    [Queue("recommendations")]
    public async Task ProcessNewListingsForUsersAsync()
    {
        _logger.LogInformation("Processing new listings for user notifications");

        try
        {
            // Get listings added in the last 4 hours
            var cutoffTime = DateTime.UtcNow.AddHours(-4);

            var newListings = await _dbContext.BoatListings
                .Where(bl => bl.FirstSeenDate >= cutoffTime)
                .Where(bl => bl.IsActive)
                .Select(bl => new
                {
                    bl.Id,
                    bl.Title,
                    bl.Price,
                    bl.Location,
                    bl.BoatType,
                    bl.Year,
                    bl.LengthOverall
                })
                .ToListAsync();

            if (!newListings.Any())
            {
                _logger.LogDebug("No new listings found in the last 4 hours");
                return;
            }

            _logger.LogInformation("Found {Count} new listings to process for user matching", newListings.Count);

            // Get active users with saved searches or preferences
            var usersWithPreferences = await _dbContext.Users
                .Where(u => u.LastLoginDate >= DateTime.UtcNow.AddDays(-30))
                .Select(u => new
                {
                    u.Id,
                    u.AspNetUserId,
                    u.Email
                })
                .ToListAsync();

            // Batch-load all user preferences upfront to avoid N+1 queries in the loop
            var internalUserIds = usersWithPreferences.Select(u => u.Id).ToList();
            var allPreferences = await _dbContext.UserPreferences
                .Where(up => internalUserIds.Contains(up.UserId))
                .ToDictionaryAsync(up => up.UserId);

            foreach (var user in usersWithPreferences)
            {
                try
                {
                    // Look up preferences from pre-loaded dictionary instead of per-user DB query
                    var userPreferences = allPreferences.TryGetValue(user.Id, out var prefs) ? prefs : null;

                    // Find matching new listings
                    var matchingListings = newListings.Where(listing =>
                    {
                        // If user has no preferences, skip matching
                        if (userPreferences == null) return false;
                        var matches = true;

                        // Check price range
                        if (userPreferences.MinPrice.HasValue && listing.Price < userPreferences.MinPrice)
                            matches = false;
                        if (userPreferences.MaxPrice.HasValue && listing.Price > userPreferences.MaxPrice)
                            matches = false;

                        // Check length range
                        if (userPreferences.MinLength.HasValue && listing.LengthOverall < userPreferences.MinLength)
                            matches = false;
                        if (userPreferences.MaxLength.HasValue && listing.LengthOverall > userPreferences.MaxLength)
                            matches = false;

                        // Check boat types
                        if (userPreferences.PreferredBoatTypes?.Any() == true &&
                            !string.IsNullOrEmpty(listing.BoatType) &&
                            !userPreferences.PreferredBoatTypes.Contains(listing.BoatType, StringComparer.OrdinalIgnoreCase))
                            matches = false;

                        return matches;
                    }).ToList();

                    if (matchingListings.Any())
                    {
                        // Notify user about matching new listings
                        await _hubContext.Clients.Group($"user-{user.AspNetUserId}")
                            .SendAsync(SignalRMethods.Notification.NewMatchingListings, new
                            {
                                count = matchingListings.Count,
                                listings = matchingListings.Take(5).Select(l => new
                                {
                                    id = l.Id,
                                    title = l.Title,
                                    price = l.Price,
                                    location = l.Location
                                }),
                                message = matchingListings.Count == 1
                                    ? "A new boat matching your preferences was just listed!"
                                    : $"{matchingListings.Count} new boats matching your preferences were just listed!",
                                timestamp = DateTime.UtcNow
                            });

                        _logger.LogDebug("Notified user {UserId} about {Count} matching new listings",
                            user.Id, matchingListings.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to process new listings for user {UserId}", user.Id);
                }
            }

            _logger.LogInformation("Completed new listings processing for {Count} users", usersWithPreferences.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process new listings for users");
            throw;
        }
    }

    /// <summary>
    /// Generate trending recommendations for users based on market activity.
    /// Runs every 6 hours.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    [Queue("recommendations")]
    public async Task GenerateTrendingRecommendationsAsync()
    {
        _logger.LogInformation("Generating trending recommendations");

        try
        {
            // Get trending boats
            var trendingBoats = await _similarity.GetTrendingBoatsAsync(20);

            if (!trendingBoats.Any())
            {
                _logger.LogDebug("No trending boats found");
                return;
            }

            // Broadcast to all recommendation subscribers
            await _hubContext.Clients.Group("recommendations")
                .SendAsync(SignalRMethods.Recommendation.TrendingBoatsUpdate, new
                {
                    boats = trendingBoats,
                    count = trendingBoats.Count,
                    timestamp = DateTime.UtcNow
                });

            _logger.LogInformation("Broadcast {Count} trending boats to subscribers", trendingBoats.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate trending recommendations");
            throw;
        }
    }

    /// <summary>
    /// Refresh similar boats for recently viewed listings.
    /// Helps users discover alternatives to boats they've shown interest in.
    /// </summary>
    [Queue("recommendations")]
    public async Task RefreshSimilarBoatsForRecentViewsAsync(string aspNetUserId)
    {
        _logger.LogDebug("Refreshing similar boats for recent views - user {UserId}", aspNetUserId);

        try
        {
            // Get user's recently viewed boats
            var recentViews = await _dbContext.UserInteractions
                .Where(ui => ui.User!.AspNetUserId == aspNetUserId)
                .Where(ui => ui.InteractionType == "view" || ui.InteractionType == "detail_view")
                .Where(ui => ui.InteractionDate >= DateTime.UtcNow.AddDays(-7))
                .Where(ui => ui.BoatListingId.HasValue)
                .OrderByDescending(ui => ui.InteractionDate)
                .Select(ui => ui.BoatListingId!.Value)
                .Distinct()
                .Take(5)
                .ToListAsync();

            if (!recentViews.Any())
            {
                _logger.LogDebug("No recent views found for user {UserId}", aspNetUserId);
                return;
            }

            foreach (var boatId in recentViews)
            {
                try
                {
                    var similarBoats = await _similarity.FindSimilarBoatsAsync(boatId, 5);

                    if (similarBoats.Any())
                    {
                        await _hubContext.Clients.Group($"user-{aspNetUserId}")
                            .SendAsync(SignalRMethods.Recommendation.SimilarBoatsFound, new
                            {
                                originalBoatId = boatId,
                                similarBoats,
                                count = similarBoats.Count,
                                timestamp = DateTime.UtcNow
                            });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to find similar boats for boat {BoatId}", boatId);
                }
            }

            _logger.LogDebug("Refreshed similar boats for {Count} recently viewed boats", recentViews.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh similar boats for user {UserId}", aspNetUserId);
        }
    }
}
