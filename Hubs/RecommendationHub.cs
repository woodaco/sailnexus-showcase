using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Polly.CircuitBreaker;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Services;
using System.Collections.Concurrent;

namespace SailNexus.Hubs;

/// <summary>
/// Per-user recommendation stream. Every connection is placed in its own
/// <c>User_{id}</c> group and the shared <c>recommendations</c> group on connect;
/// clients cannot choose or join arbitrary groups.
///
/// FIND-002 / S16: no client-invokable send/broadcast/notify methods. Market
/// trends, score/deal-quality changes, seasonal insights and new-recommendation
/// nudges are pushed by server jobs through <c>IHubContext&lt;RecommendationHub&gt;</c>
/// (<c>RecommendationBroadcastJob</c>, <c>PerUserRecommendationRefreshJob</c>,
/// <c>DealQualityMonitorJob</c>). Client calls here only ever address the caller.
/// </summary>
[Authorize]
public class RecommendationHub : Hub
{
    // T-0688: RecommendationManager god-class split into 6 narrow managers.
    // The hub exposes personalized/trending/deal-quality/interaction-tracking
    // surfaces over SignalR so composes the corresponding 4 narrow managers.
    private readonly IPersonalizedRecommendationManager _personalized;
    private readonly IBoatSimilarityManager _similarity;
    private readonly IDealQualityAnalyzer _dealQuality;
    private readonly IUserPreferencesManager _userPreferences;
    private readonly IUserService _userService;
    private readonly ILogger<RecommendationHub> _logger;
    private readonly IMemoryCache _cache;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IHubContext<RecommendationHub> _hubContext;
    private static readonly ConcurrentDictionary<string, HashSet<string>> _userConnections = new();
    private static readonly ConcurrentDictionary<string, DateTime> _lastRecommendationUpdate = new();
    private static readonly ConcurrentDictionary<string, DateTime> _connectionLastSeen = new();
    private static readonly TimeSpan StaleConnectionThreshold = TimeSpan.FromHours(1);
    private const int RECOMMENDATION_CACHE_MINUTES = 15;

    public RecommendationHub(
        IPersonalizedRecommendationManager personalized,
        IBoatSimilarityManager similarity,
        IDealQualityAnalyzer dealQuality,
        IUserPreferencesManager userPreferences,
        IUserService userService,
        ILogger<RecommendationHub> logger,
        IMemoryCache cache,
        IServiceScopeFactory serviceScopeFactory,
        IHubContext<RecommendationHub> hubContext)
    {
        _personalized = personalized;
        _similarity = similarity;
        _dealQuality = dealQuality;
        _userPreferences = userPreferences;
        _userService = userService;
        _logger = logger;
        _cache = cache;
        _serviceScopeFactory = serviceScopeFactory;
        _hubContext = hubContext;
    }

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        _logger.LogInformation(
            "SignalR hub connect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(RecommendationHub), Context.ConnectionId, userId ?? "(anonymous)");

        if (!string.IsNullOrEmpty(userId))
        {
            var connections = _userConnections.GetOrAdd(userId, _ => new HashSet<string>());
            lock (connections)
            {
                connections.Add(Context.ConnectionId);
            }
            _connectionLastSeen[Context.ConnectionId] = DateTime.UtcNow;

            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");
            await Groups.AddToGroupAsync(Context.ConnectionId, "recommendations");

            // Fire-and-forget: don't await so the LLM call isn't cancelled when the user
            // navigates to another page (which disconnects the hub and cancels the token).
            // Results are sent via the user's group, which works across reconnections.
            _ = SendInitialRecommendations(userId);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            if (_userConnections.TryGetValue(userId, out var connections))
            {
                bool isEmpty;
                lock (connections)
                {
                    connections.Remove(Context.ConnectionId);
                    isEmpty = connections.Count == 0;
                }

                if (isEmpty)
                {
                    _userConnections.TryRemove(userId, out _);
                }
            }

            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"User_{userId}");
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, "recommendations");
            _connectionLastSeen.TryRemove(Context.ConnectionId, out _);

            CleanupStaleEntries();
        }

        _logger.LogInformation(
            "SignalR hub disconnect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(RecommendationHub), Context.ConnectionId, userId ?? "(anonymous)");

        await base.OnDisconnectedAsync(exception);
    }

    public async Task RequestRecommendationsRefresh(RecommendationRequest request)
    {
        var userId = Context.UserIdentifier;
        if (string.IsNullOrEmpty(userId))
            return;

        try
        {
            var cacheKey = $"recommendations_{userId}";
            if (_cache.TryGetValue(cacheKey, out RecommendationResult? cachedRecommendations) && cachedRecommendations != null)
            {
                var lastUpdate = _lastRecommendationUpdate.GetValueOrDefault(userId, DateTime.MinValue);
                if (DateTime.UtcNow - lastUpdate < TimeSpan.FromMinutes(5))
                {
                    await Clients.Caller.SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, cachedRecommendations);
                    _logger.LogDebug("Sent cached recommendations to user {UserId}", userId);
                    return;
                }
            }

            var recommendations = await _personalized.GetPersonalizedRecommendationsAsync(userId, request);
            await PushRecommendationsToUserAsync(userId, recommendations);
        }
        catch (OperationCanceledException)
        {
            // TaskCanceledException inherits from OperationCanceledException so this catches both
            _logger.LogDebug("Recommendations refresh cancelled for user {UserId}", userId);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("AI service"))
        {
            _logger.LogWarning("LLM service not ready for recommendations refresh for user {UserId}: {Message}", userId, ex.Message);

            if (await SendCachedRecommendationsIfAvailable(userId))
            {
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
                {
                    error = "AI service is warming up. Showing cached recommendations.",
                    timestamp = DateTime.UtcNow,
                    fallback = true,
                    isStartup = true
                });
            }
            else
            {
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
                {
                    error = "AI recommendations are warming up. Please try again in a moment.",
                    timestamp = DateTime.UtcNow,
                    fallback = false,
                    isStartup = true
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing recommendations for user {UserId}", userId);

            if (await SendCachedRecommendationsIfAvailable(userId))
            {
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
                {
                    error = "Using cached recommendations due to service issue",
                    timestamp = DateTime.UtcNow,
                    fallback = true
                });
            }
            else
            {
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
                {
                    error = "Failed to refresh recommendations",
                    timestamp = DateTime.UtcNow,
                    fallback = false
                });
            }
        }
    }

    public async Task TrackInteraction(int boatId, string interactionType, string? details = null)
    {
        var aspNetUserId = Context.UserIdentifier;
        if (string.IsNullOrEmpty(aspNetUserId))
            return;

        try
        {
            // Convert AspNetUserId to internal User.Id for the UserInteraction model.
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var interaction = new Models.Analytics.UserInteraction
            {
                UserId = userId,
                BoatListingId = boatId,
                InteractionType = interactionType,
                Details = details,
                InteractionDate = DateTime.UtcNow
            };

            // Manager handles AspNetUserId → User conversion internally.
            await _userPreferences.TrackUserInteractionAsync(aspNetUserId, interaction);

            await Clients.Caller.SendAsync(SignalRMethods.Recommendation.InteractionTracked, new
            {
                boatId,
                interactionType,
                timestamp = DateTime.UtcNow
            });
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Interaction tracking cancelled for user {AspNetUserId}", aspNetUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking interaction for user {AspNetUserId}", aspNetUserId);
        }
    }

    public async Task GetTrendingBoats(int count = 10)
    {
        try
        {
            var trendingBoats = await _similarity.GetTrendingBoatsAsync(count);
            await Clients.Caller.SendAsync(SignalRMethods.Recommendation.TrendingBoatsUpdate, trendingBoats);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Trending boats request cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting trending boats");
            await Clients.Caller.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
            {
                error = "Failed to get trending boats",
                timestamp = DateTime.UtcNow
            });
        }
    }

    public async Task MonitorDealQuality(int boatId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"deal-monitor-{boatId}");
        _logger.LogDebug("Connection {ConnectionId} monitoring deal quality for boat {BoatId}", Context.ConnectionId, boatId);

        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            try
            {
                var userPreferences = await _userPreferences.GetUserPreferencesAsync(userId);
                var dealQuality = await _dealQuality.AnalyzeDealQualityAsync(boatId, userPreferences);
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.DealQualityUpdate, new
                {
                    boatId,
                    dealQuality,
                    timestamp = DateTime.UtcNow
                });
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("Deal quality monitoring cancelled for boat {BoatId}", boatId);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("AI service"))
            {
                _logger.LogWarning("LLM service not ready for deal quality analysis: {Message}", ex.Message);
                await Clients.Caller.SendAsync(SignalRMethods.Recommendation.DealQualityError, new
                {
                    boatId,
                    error = "AI analysis is warming up. Please try again in a moment.",
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting initial deal quality for boat {BoatId}", boatId);
            }
        }
    }

    public async Task StopMonitoringDealQuality(int boatId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"deal-monitor-{boatId}");
        _logger.LogDebug("Connection {ConnectionId} stopped monitoring boat {BoatId}", Context.ConnectionId, boatId);
    }

    /// <summary>
    /// Caches a freshly computed result and pushes it to the caller's own user
    /// group. Only ever reached from <see cref="RequestRecommendationsRefresh"/>,
    /// whose user id comes from <c>Context.UserIdentifier</c> — never from a
    /// client argument.
    /// </summary>
    private async Task PushRecommendationsToUserAsync(string userId, RecommendationResult recommendations)
    {
        try
        {
            var cacheKey = $"recommendations_{userId}";
            _cache.Set(cacheKey, recommendations, TimeSpan.FromMinutes(RECOMMENDATION_CACHE_MINUTES));

            await Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, recommendations);
            _lastRecommendationUpdate[userId] = DateTime.UtcNow;
            _logger.LogDebug("Sent personalized recommendations to user {UserId}", userId);
        }
        catch (BrokenCircuitException)
        {
            _logger.LogWarning("Circuit breaker is open - recommendation for user {UserId} will be retried later", userId);
            await SendCachedRecommendationsIfAvailable(userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending personalized recommendations to user {UserId}", userId);
        }
    }

    private async Task SendInitialRecommendations(string userId)
    {
        // Runs fire-and-forget after OnConnectedAsync returns, so the hub instance
        // is disposed — use _hubContext.Clients instead of this.Clients.
        var clients = _hubContext.Clients;
        var userGroup = clients.Group($"User_{userId}");

        try
        {
            if (await SendCachedRecommendationsIfAvailable(userId, clients))
            {
                return;
            }

            var request = new RecommendationRequest { Count = 10 };

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            try
            {
                // New DI scope: the hub's original scope is disposed by the time we run
                // here, so the scoped DbContext would throw ObjectDisposedException.
                using var scope = _serviceScopeFactory.CreateScope();
                var personalized = scope.ServiceProvider.GetRequiredService<IPersonalizedRecommendationManager>();

                // Pass the 30-second timeout CT down so a hub-side timeout
                // actually cancels the underlying LLM HTTP call. Without
                // this, the LLM keeps streaming and holds the shared
                // distributed-semaphore slot for minutes.
                var recommendations = await personalized.GetPersonalizedRecommendationsAsync(userId, request, cts.Token);

                var cacheKey = $"recommendations_{userId}";
                _cache.Set(cacheKey, recommendations, TimeSpan.FromMinutes(RECOMMENDATION_CACHE_MINUTES));
                await userGroup.SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, recommendations);
                _lastRecommendationUpdate[userId] = DateTime.UtcNow;
                _logger.LogDebug("Sent personalized recommendations to user {UserId}", userId);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                _logger.LogWarning("Initial recommendations timed out for user {UserId}", userId);
                if (!await SendCachedRecommendationsIfAvailable(userId, clients))
                {
                    await userGroup.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
                    {
                        error = "Recommendations are still loading. Please refresh in a moment.",
                        timestamp = DateTime.UtcNow,
                        isInitial = true,
                        isTimeout = true
                    });
                }
            }
        }
        catch (OperationCanceledException)
        {
            // TaskCanceledException inherits from OperationCanceledException so this catches both
            _logger.LogDebug("Initial recommendations cancelled for user {UserId}", userId);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("AI service"))
        {
            _logger.LogWarning("LLM service not ready for initial recommendations for user {UserId}: {Message}", userId, ex.Message);
            await userGroup.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
            {
                error = "AI recommendations are warming up. Please try again in a moment.",
                timestamp = DateTime.UtcNow,
                isInitial = true,
                isStartup = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending initial recommendations to user {UserId}", userId);
            await userGroup.SendAsync(SignalRMethods.Recommendation.RecommendationError, new
            {
                error = "Unable to load recommendations at this time",
                timestamp = DateTime.UtcNow,
                isInitial = true
            });
        }
    }

    /// <summary>
    /// Drop tracking entries that haven't been seen past <see cref="StaleConnectionThreshold"/>.
    /// Called during disconnection to keep the static dictionaries bounded.
    /// </summary>
    private void CleanupStaleEntries()
    {
        var now = DateTime.UtcNow;

        var staleConnectionIds = _connectionLastSeen.ToArray()
            .Where(kvp => now - kvp.Value > StaleConnectionThreshold)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var connectionId in staleConnectionIds)
        {
            _connectionLastSeen.TryRemove(connectionId, out _);
        }

        var userEntries = _userConnections.ToArray();
        foreach (var entry in userEntries)
        {
            lock (entry.Value)
            {
                entry.Value.RemoveWhere(connId => staleConnectionIds.Contains(connId));

                if (entry.Value.Count == 0)
                {
                    _userConnections.TryRemove(entry.Key, out _);
                }
            }
        }

        var connectedUserIds = _userConnections.Keys.ToHashSet();
        var staleUpdateEntries = _lastRecommendationUpdate.ToArray()
            .Where(kvp => !connectedUserIds.Contains(kvp.Key) && now - kvp.Value > StaleConnectionThreshold)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var userId in staleUpdateEntries)
        {
            _lastRecommendationUpdate.TryRemove(userId, out _);
        }

        var totalCleaned = staleConnectionIds.Count + staleUpdateEntries.Count;
        if (totalCleaned > 0)
        {
            _logger.LogDebug("Cleaned up {Count} stale tracking entries from RecommendationHub ({Connections} connections, {Updates} update records)",
                totalCleaned, staleConnectionIds.Count, staleUpdateEntries.Count);
        }
    }

    /// <summary>
    /// When called from fire-and-forget context, pass externalClients to avoid using
    /// the disposed hub instance.
    /// </summary>
    private async Task<bool> SendCachedRecommendationsIfAvailable(string userId, IHubClients? externalClients = null)
    {
        var cacheKey = $"recommendations_{userId}";
        if (_cache.TryGetValue(cacheKey, out RecommendationResult? cachedRecommendations) && cachedRecommendations != null)
        {
            try
            {
                var target = externalClients != null
                    ? externalClients.Group($"User_{userId}")
                    : Clients.Group($"User_{userId}");
                await target.SendAsync(SignalRMethods.Recommendation.PersonalizedRecommendations, cachedRecommendations);
                _logger.LogDebug("Sent cached recommendations to user {UserId}", userId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send cached recommendations to user {UserId}", userId);
            }
        }
        return false;
    }

    public Task<object> GetServiceHealth()
    {
        try
        {
            return Task.FromResult<object>(new
            {
                Status = "Healthy",
                ActiveConnections = _userConnections.Count,
                CachedRecommendations = _cache.GetType().Name,
                LastRecommendationUpdates = _lastRecommendationUpdate.Count,
                CircuitBreakerState = "NotConfigured",
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendation service health");
            return Task.FromResult<object>(new
            {
                Status = "Unhealthy",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Admin tool: drop a user's cached recommendations so the next refresh
    /// recomputes them. The method-level role gate stops ordinary callers at
    /// the SignalR invocation layer; the inline check is defence in depth for
    /// any path that reaches the body without that middleware.
    /// </summary>
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task ClearUserCache(string userId)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        if (Context.User?.IsInRole(RoleNames.Admin) != true && Context.User?.IsInRole(RoleNames.SuperAdmin) != true)
        {
            _logger.LogWarning("User {CallerId} attempted to clear recommendation cache for {TargetId} without an admin role", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            var cacheKey = $"recommendations_{userId}";
            _cache.Remove(cacheKey);
            _lastRecommendationUpdate.TryRemove(userId, out _);

            _logger.LogDebug("Cleared cache for user {UserId}", userId);

            await Clients.Group($"User_{userId}").SendAsync(SignalRMethods.Recommendation.CacheCleared, new
            {
                message = "Recommendation cache cleared",
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing cache for user {UserId}", userId);
        }
    }
}
