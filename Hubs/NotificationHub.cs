using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using System.Collections.Concurrent;
using System.Security.Claims;

namespace SailNexus.Hubs;

/// <summary>
/// Real-time notification hub. Connection limits and timeouts come from
/// <see cref="SignalRConfiguration"/> in the database.
///
/// Single SignalR client contract — the frontend (signalrService.svelte.ts)
/// opens one notificationConnection against /notificationHub and uses every
/// method declared here. Per T-0688 the previous /Sub/ partial split
/// (Connection / Sending / Advanced) was merged into this one file because
/// splitting into multiple Hub classes would require multiple JS
/// connections and break the SignalR contract.
///
/// FIND-002 / S16: the hub exposes NO client-invokable send/broadcast methods.
/// Clients manage only their own group membership and their own read state;
/// every notification, alert and admin push is produced server-side through
/// <c>IHubContext&lt;NotificationHub&gt;</c> (e.g. <c>InboxChannelAdapter</c>,
/// <c>AlertSubscriptionManager</c>, <c>TransactionalEmailService</c>).
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    private readonly ILogger<NotificationHub> _logger;
    private readonly IMemoryCache _cache;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IHubContext<RecommendationHub> _recommendationHubContext;
    private static readonly ConcurrentDictionary<string, List<string>> _userConnections = new();
    private static readonly ConcurrentDictionary<string, DateTime> _lastActivity = new();
    private static readonly ConcurrentDictionary<string, DateTime> _connectionLastSeen = new();
    private static readonly TimeSpan StaleConnectionThreshold = TimeSpan.FromHours(1);

    // Cached config values (static so they are shared across all hub instances)
    private static SignalRConfiguration? s_cachedConfig;
    private static DateTime s_configLoadedAt = DateTime.MinValue;
    private static readonly TimeSpan ConfigCacheDuration = TimeSpan.FromMinutes(1);
    private static readonly SemaphoreSlim s_configLock = new(1, 1);

    public NotificationHub(
        ILogger<NotificationHub> logger,
        IMemoryCache cache,
        IDatabaseConfigurationProvider configProvider,
        IServiceScopeFactory serviceScopeFactory,
        IHubContext<RecommendationHub> recommendationHubContext)
    {
        _logger = logger;
        _cache = cache;
        _configProvider = configProvider;
        _serviceScopeFactory = serviceScopeFactory;
        _recommendationHubContext = recommendationHubContext;
    }

    private async Task<SignalRConfiguration> GetSignalRConfigAsync()
    {
        if (s_cachedConfig != null && DateTime.UtcNow - s_configLoadedAt < ConfigCacheDuration)
        {
            return s_cachedConfig;
        }

        await s_configLock.WaitAsync();
        try
        {
            if (s_cachedConfig != null && DateTime.UtcNow - s_configLoadedAt < ConfigCacheDuration)
            {
                return s_cachedConfig;
            }

            s_cachedConfig = await _configProvider.GetSignalRConfigurationAsync();
            s_configLoadedAt = DateTime.UtcNow;
            return s_cachedConfig;
        }
        finally
        {
            s_configLock.Release();
        }
    }

    // ── Connection lifecycle ────────────────────────────────────────────────

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    /// <summary>
    /// True only when <paramref name="userId"/> names the authenticated caller.
    /// A null/empty id never matches, so an unauthenticated-identifier edge case
    /// can't join the degenerate <c>User_</c> group.
    /// </summary>
    private bool IsCaller(string? userId) =>
        !string.IsNullOrEmpty(userId)
        && string.Equals(Context.UserIdentifier, userId, StringComparison.Ordinal);

    public async Task JoinUserGroup(string userId)
    {
        if (!IsCaller(userId))
        {
            _logger.LogWarning("User {AuthenticatedUserId} attempted to join notification group for different user {TargetUserId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");
            _logger.LogInformation("User {UserId} joined notification group", userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinUserGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding user {UserId} to notification group", userId);
        }
    }

    public async Task LeaveUserGroup(string userId)
    {
        if (!IsCaller(userId))
        {
            _logger.LogWarning("User {AuthenticatedUserId} attempted to leave notification group for different user {TargetUserId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"User_{userId}");
            _logger.LogInformation("User {UserId} left notification group", userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveUserGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing user {UserId} from notification group", userId);
        }
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var userRole = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        _logger.LogInformation(
            "SignalR hub connect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(NotificationHub), Context.ConnectionId, userId ?? "(anonymous)");

        if (!string.IsNullOrEmpty(userId))
        {
            if (!await EnforceConnectionLimitsAsync(userId))
            {
                _logger.LogWarning("Connection limit exceeded for user {UserId}", userId);
                Context.Abort();
                return;
            }

            TrackUserConnection(userId, Context.ConnectionId);

            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");

            if (userRole)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "AdminNotifications");
                _logger.LogInformation("Admin user {UserId} joined admin group", userId);
            }

            _lastActivity[Context.ConnectionId] = DateTime.UtcNow;
            _connectionLastSeen[Context.ConnectionId] = DateTime.UtcNow;
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!string.IsNullOrEmpty(userId))
        {
            CleanupUserConnection(userId, Context.ConnectionId);

            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"User_{userId}");

            var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;
            if (isAdmin)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, "AdminNotifications");
            }

            _lastActivity.TryRemove(Context.ConnectionId, out _);
            _connectionLastSeen.TryRemove(Context.ConnectionId, out _);

            CleanupStaleConnections();
        }

        if (exception != null)
        {
            _logger.LogWarning(exception,
                "SignalR hub disconnect (with error): hub={HubName} connectionId={ConnectionId} userId={UserId}",
                nameof(NotificationHub), Context.ConnectionId, userId ?? "(anonymous)");
        }
        else
        {
            _logger.LogInformation(
                "SignalR hub disconnect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
                nameof(NotificationHub), Context.ConnectionId, userId ?? "(anonymous)");
        }

        await base.OnDisconnectedAsync(exception);
    }

    // ── Admin / scraper groups, preferences, read state ─────────────────────

    public async Task JoinAdminGroup()
    {
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId) && isAdmin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "AdminNotifications");
            _logger.LogInformation("Admin user {UserId} joined admin notifications group", userId);
        }
    }

    public async Task LeaveAdminGroup()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "AdminNotifications");
    }

    public async Task SubscribeToScraper(int scraperId)
    {
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId) && isAdmin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Scraper_{scraperId}");
            _logger.LogInformation("Admin user {UserId} subscribed to scraper {ScraperConfigurationId} notifications", userId, scraperId);
        }
    }

    public async Task UnsubscribeFromScraper(int scraperId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Scraper_{scraperId}");
    }

    /// <summary>
    /// Update notification preferences. Confirmation is sent through
    /// <see cref="RecommendationHub"/> because the frontend listens for
    /// PreferencesUpdated on the recommendation connection.
    /// </summary>
    public async Task UpdateNotificationPreferences(string preferences)
    {
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            await _recommendationHubContext.Clients.Group($"User_{userId}")
                .SendAsync(SignalRMethods.Recommendation.PreferencesUpdated, preferences);
            _logger.LogInformation("User {UserId} updated notification preferences", userId);
        }
    }

    public async Task MarkNotificationAsRead(long notificationId)
    {
        var aspNetUserId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId)) return;

        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            // NotificationEvent.UserId is int; map from AspNetUserId to scope the update.
            var appUserId = await context.Users
                .AsNoTracking()
                .Where(u => u.AspNetUserId == aspNetUserId)
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync();
            if (appUserId is null) return;

            await context.NotificationEvents
                .Where(e => e.Id == notificationId
                    && e.UserId == appUserId.Value
                    && e.ReadAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReadAt, _ => DateTime.UtcNow));

            await Clients.Group($"User_{aspNetUserId}").SendAsync(SignalRMethods.Notification.NotificationRead, notificationId);
            _logger.LogDebug("User {UserId} marked notification {NotificationId} as read", aspNetUserId, notificationId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("MarkNotificationAsRead cancelled for user {UserId}", aspNetUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error persisting notification {NotificationId} as read for user {UserId}", notificationId, aspNetUserId);
        }
    }

    public async Task MarkAllNotificationsAsRead()
    {
        var aspNetUserId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId)) return;

        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var appUserId = await context.Users
                .AsNoTracking()
                .Where(u => u.AspNetUserId == aspNetUserId)
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync();
            if (appUserId is null) return;

            await context.NotificationEvents
                .Where(e => e.UserId == appUserId.Value && e.ReadAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReadAt, _ => DateTime.UtcNow));

            await Clients.Group($"User_{aspNetUserId}").SendAsync(SignalRMethods.Notification.AllNotificationsRead, new
            {
                userId = aspNetUserId,
                markedAt = DateTime.UtcNow
            });
            _logger.LogDebug("User {UserId} marked all notifications as read", aspNetUserId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("MarkAllNotificationsAsRead cancelled for user {UserId}", aspNetUserId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error persisting mark-all-read for user {UserId}", aspNetUserId);
        }
    }

    // ── Connection tracking helpers ─────────────────────────────────────────

    private async Task<bool> EnforceConnectionLimitsAsync(string userId)
    {
        var config = await GetSignalRConfigAsync();
        var connections = _userConnections.GetOrAdd(userId, _ => new List<string>());
        var activityTimeout = TimeSpan.FromMinutes(config.ConnectionActivityTimeoutMinutes);

        // Mutate in-place under the same lock that TrackUserConnection uses,
        // preventing a race where a new list reference replaces a concurrent Add.
        int activeCount;
        lock (connections)
        {
            connections.RemoveAll(connectionId =>
                !_lastActivity.ContainsKey(connectionId) ||
                DateTime.UtcNow - _lastActivity[connectionId] >= activityTimeout);
            activeCount = connections.Count;
        }

        return activeCount < config.MaxConnectionsPerUser;
    }

    private void TrackUserConnection(string userId, string connectionId)
    {
        var connections = _userConnections.GetOrAdd(userId, _ => new List<string>());
        lock (connections)
        {
            if (!connections.Contains(connectionId))
            {
                connections.Add(connectionId);
            }
        }
    }

    private void CleanupUserConnection(string userId, string connectionId)
    {
        if (_userConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                connections.Remove(connectionId);
                if (connections.Count == 0)
                {
                    _userConnections.TryRemove(userId, out _);
                }
            }
        }
    }

    /// <summary>
    /// Drop tracking entries that haven't been seen past <see cref="StaleConnectionThreshold"/>.
    /// Called during disconnection to keep the static dictionaries bounded.
    /// </summary>
    private void CleanupStaleConnections()
    {
        var now = DateTime.UtcNow;

        var staleConnectionIds = _connectionLastSeen.ToArray()
            .Where(kvp => now - kvp.Value > StaleConnectionThreshold)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var connectionId in staleConnectionIds)
        {
            _connectionLastSeen.TryRemove(connectionId, out _);
            _lastActivity.TryRemove(connectionId, out _);
        }

        var userEntries = _userConnections.ToArray();
        foreach (var entry in userEntries)
        {
            lock (entry.Value)
            {
                entry.Value.RemoveAll(connId =>
                    !_connectionLastSeen.ContainsKey(connId) &&
                    staleConnectionIds.Contains(connId));

                if (entry.Value.Count == 0)
                {
                    _userConnections.TryRemove(entry.Key, out _);
                }
            }
        }

        if (staleConnectionIds.Count > 0)
        {
            _logger.LogDebug("Cleaned up {Count} stale connection tracking entries from NotificationHub", staleConnectionIds.Count);
        }
    }

    public async Task JoinUserAlertGroup(string userId)
    {
        if (!IsCaller(userId))
        {
            _logger.LogWarning("User {AuthenticatedUserId} attempted to join alert group for different user {TargetUserId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"UserAlerts_{userId}");
            _logger.LogDebug("Connection {ConnectionId} joined user alerts group for {UserId}", Context.ConnectionId, userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinUserAlertGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error joining user alerts group for {UserId}", userId);
        }
    }

    public async Task LeaveUserAlertGroup(string userId)
    {
        if (!IsCaller(userId))
        {
            _logger.LogWarning("User {AuthenticatedUserId} attempted to leave alert group for different user {TargetUserId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"UserAlerts_{userId}");
            _logger.LogDebug("Connection {ConnectionId} left user alerts group for {UserId}", Context.ConnectionId, userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveUserAlertGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error leaving user alerts group for {UserId}", userId);
        }
    }

    public async Task SubscribeToAlert(int alertId)
    {
        try
        {
            // IDOR check: verify the authenticated user owns this alert.
            var aspNetUserId = Context.UserIdentifier;
            if (string.IsNullOrEmpty(aspNetUserId))
            {
                _logger.LogWarning("SubscribeToAlert called without authenticated user for alert {AlertId}", alertId);
                return;
            }

            using var scope = _serviceScopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var internalUser = await context.Users
                .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId);
            if (internalUser == null)
            {
                _logger.LogWarning("SubscribeToAlert: No internal user found for ASP.NET Identity ID {AspNetUserId}", aspNetUserId);
                return;
            }

            var alert = await context.AlertSubscriptions
                .FirstOrDefaultAsync(s => s.Id == alertId);
            if (alert == null || alert.UserId != internalUser.Id)
            {
                _logger.LogWarning("User {UserId} attempted to subscribe to alert {AlertId} they do not own", aspNetUserId, alertId);
                return;
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, $"Alert_{alertId}");
            _logger.LogDebug("Connection {ConnectionId} subscribed to alert {AlertId}", Context.ConnectionId, alertId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("SubscribeToAlert cancelled for alert {AlertId}", alertId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error subscribing to alert {AlertId}", alertId);
        }
    }

    public async Task UnsubscribeFromAlert(int alertId)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Alert_{alertId}");
            _logger.LogDebug("Connection {ConnectionId} unsubscribed from alert {AlertId}", Context.ConnectionId, alertId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("UnsubscribeFromAlert cancelled for alert {AlertId}", alertId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from alert {AlertId}", alertId);
        }
    }

}
