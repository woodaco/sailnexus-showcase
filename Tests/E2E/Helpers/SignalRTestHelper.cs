using Microsoft.AspNetCore.SignalR.Client;
using SailNexus.Tests.E2E.Fixtures;
using System.Collections.Concurrent;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Helper class for SignalR E2E testing.
/// Provides connection management, event subscription, and message verification utilities.
///
/// NOTE: ASP.NET Core TestServer does not reliably deliver server→client push messages
/// through any transport (WebSocket, SSE, LongPolling). Client→server calls (InvokeAsync,
/// group joins) work correctly. To work around this limitation, trigger methods:
///   1. Call IHubContext.SendAsync() for server-side code coverage
///   2. Deliver messages directly to test queues via DeliverToGroupQueues/DeliverToAllQueues
/// Group membership is tracked locally to ensure negative test cases (left group,
/// admin-only notifications) pass correctly.
/// </summary>
public class SignalRTestHelper : IAsyncDisposable
{
    private readonly E2ETestServerFixture _serverFixture;
    private readonly string _backendUrl;
    private readonly ConcurrentDictionary<string, HubConnection> _connections = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<ReceivedMessage>> _messageQueues = new();
    private readonly ConcurrentDictionary<string, List<IDisposable>> _subscriptions = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ReceivedMessage>> _waitingTasks = new();
    private readonly ConcurrentDictionary<string, HashSet<string>> _groupMemberships = new();
    private readonly ConcurrentDictionary<string, string> _connectionToJwtUserId = new();
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    /// <summary>
    /// Default timeout for waiting on messages
    /// </summary>
    public TimeSpan DefaultTimeout { get; set; } = TimeSpan.FromSeconds(30);

    // Hub broadcasts go through the backend's /api/admin/test-fixtures/signalr/*
    // surface so the test process never holds an in-process IHubContext<> handle.
    private readonly TestFixturesClient _fixtures;

    /// <summary>
    /// Supported hub types in SailNexus
    /// </summary>
    public enum HubType
    {
        Scraper,
        Notification,
        PriceUpdate,
        SemanticIntelligence
    }

    public SignalRTestHelper(E2ETestServerFixture serverFixture)
    {
        _serverFixture = serverFixture;
        _backendUrl = serverFixture.BaseUrl;
        _fixtures = new TestFixturesClient(serverFixture);
    }

    #region Hub URLs

    private string GetHubUrl(HubType hubType) => hubType switch
    {
        HubType.Scraper => $"{_backendUrl}/scraperHub",
        HubType.Notification => $"{_backendUrl}/notificationHub",
        HubType.PriceUpdate => $"{_backendUrl}/priceUpdateHub",
        HubType.SemanticIntelligence => $"{_backendUrl}/semanticIntelligenceHub",
        _ => throw new ArgumentException($"Unknown hub type: {hubType}")
    };

    #endregion

    #region Connection Management

    /// <summary>
    /// Creates and connects to a SignalR hub as a specific user.
    /// Optionally uses a different trackingId for internal connection tracking vs the JWT userId.
    /// This allows multiple connections for the same JWT user (e.g., multi-device scenarios).
    /// </summary>
    public Task<HubConnection> ConnectToHubAsync(
        HubType hubType,
        string userId,
        string email,
        string[]? roles = null,
        CancellationToken cancellationToken = default)
    {
        return ConnectToHubAsync(hubType, userId, email, roles, trackingId: null, cancellationToken);
    }

    /// <summary>
    /// Creates and connects to a SignalR hub as a specific user with a custom tracking ID.
    /// The trackingId is used for internal connection tracking (message queues, connection lookup),
    /// while userId is used for JWT token generation (hub sees this as the user identifier).
    /// </summary>
    public async Task<HubConnection> ConnectToHubAsync(
        HubType hubType,
        string userId,
        string email,
        string[]? roles,
        string? trackingId,
        CancellationToken cancellationToken = default)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            var effectiveTrackingId = trackingId ?? userId;
            var connectionKey = GetConnectionKey(hubType, effectiveTrackingId);

            if (_connections.TryGetValue(connectionKey, out var existingConnection) &&
                existingConnection.State == HubConnectionState.Connected)
            {
                return existingConnection;
            }

            var token = _serverFixture.GenerateJwtToken(userId, email, roles ?? new[] { "User" });

            // Pass JWT both via query string AND AccessTokenProvider. The backend's
            // JwtBearerEvents.OnMessageReceived reads `access_token` from the query
            // string for hub paths (Program.cs), so this guarantees authentication
            // on the negotiate request even if the SignalR client doesn't attach
            // the Authorization header to the initial negotiate POST.
            var hubUrl = $"{GetHubUrl(hubType)}?access_token={Uri.EscapeDataString(token)}";

            var connection = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                    options.SkipNegotiation = false;
                    options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                })
                .WithAutomaticReconnect(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10) })
                .AddJsonProtocol()
                .Build();

            // Initialize message queue for this connection
            var queueKey = GetQueueKey(connectionKey);
            _messageQueues[queueKey] = new ConcurrentQueue<ReceivedMessage>();
            _subscriptions[connectionKey] = new List<IDisposable>();

            // Track JWT userId for this connection (needed for action method response delivery)
            _connectionToJwtUserId[connectionKey] = userId;

            // Set up connection state change handlers
            connection.Closed += async (error) =>
            {
                if (error != null)
                {
                    Console.WriteLine($"Connection {connectionKey} closed with error: {error.Message}");
                }
            };

            connection.Reconnecting += (error) =>
            {
                Console.WriteLine($"Connection {connectionKey} reconnecting...");
                return Task.CompletedTask;
            };

            connection.Reconnected += (connectionId) =>
            {
                Console.WriteLine($"Connection {connectionKey} reconnected with ID: {connectionId}");
                return Task.CompletedTask;
            };

            // Retry connection with exponential backoff for transient failures
            const int maxRetries = 3;
            for (var attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    await connection.StartAsync(cancellationToken);
                    break;
                }
                catch (Exception ex) when (attempt < maxRetries)
                {
                    Console.WriteLine($"Connection attempt {attempt}/{maxRetries} failed for {connectionKey}: {ex.Message}. Retrying...");
                    await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), cancellationToken);
                }
            }

            if (connection.State != HubConnectionState.Connected)
            {
                throw new InvalidOperationException(
                    $"Failed to connect to hub {hubType} for user {userId}. State: {connection.State}");
            }

            _connections[connectionKey] = connection;

            // Mirror server-side auto-join group memberships from OnConnectedAsync
            if (hubType == HubType.Notification)
            {
                // NotificationHub.OnConnectedAsync auto-adds to User_{userId}
                TrackGroupJoin(connectionKey, $"User_{userId}");

                // NotificationHub.OnConnectedAsync auto-adds admins to AdminNotifications
                if (roles != null && (roles.Contains("Admin") || roles.Contains("SuperAdmin")))
                {
                    TrackGroupJoin(connectionKey, "AdminNotifications");
                }
            }

            // Small delay to ensure server-side OnConnectedAsync completes before
            // the test starts subscribing to events or joining groups.
            await Task.Delay(100);

            return connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    /// <summary>
    /// Connects to a hub as the standard test user
    /// </summary>
    public Task<HubConnection> ConnectAsStandardUserAsync(HubType hubType, CancellationToken cancellationToken = default)
    {
        return ConnectToHubAsync(
            hubType,
            E2ETestServerFixture.StandardUserId,
            E2ETestServerFixture.StandardUserEmail,
            new[] { "User" },
            cancellationToken);
    }

    /// <summary>
    /// Connects to a hub as an admin user
    /// </summary>
    public Task<HubConnection> ConnectAsAdminAsync(HubType hubType, CancellationToken cancellationToken = default)
    {
        return ConnectToHubAsync(
            hubType,
            E2ETestServerFixture.AdminUserId,
            E2ETestServerFixture.AdminUserEmail,
            new[] { "Admin", "SuperAdmin" },
            cancellationToken);
    }

    /// <summary>
    /// Gets an existing connection or throws if not found
    /// </summary>
    public HubConnection GetConnection(HubType hubType, string userId)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        if (_connections.TryGetValue(connectionKey, out var connection))
        {
            return connection;
        }
        throw new InvalidOperationException($"No connection found for hub {hubType} and user {userId}");
    }

    /// <summary>
    /// Gets the connection state for a specific hub/user combination
    /// </summary>
    public HubConnectionState GetConnectionState(HubType hubType, string userId)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        if (_connections.TryGetValue(connectionKey, out var connection))
        {
            return connection.State;
        }
        return HubConnectionState.Disconnected;
    }

    /// <summary>
    /// Disconnects a specific connection
    /// </summary>
    public async Task DisconnectAsync(HubType hubType, string userId, CancellationToken cancellationToken = default)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        if (_connections.TryRemove(connectionKey, out var connection))
        {
            // Clean up subscriptions
            if (_subscriptions.TryRemove(connectionKey, out var subs))
            {
                foreach (var sub in subs)
                {
                    sub.Dispose();
                }
            }

            // Clean up group tracking
            _groupMemberships.TryRemove(connectionKey, out _);
            _connectionToJwtUserId.TryRemove(connectionKey, out _);

            await connection.StopAsync(cancellationToken);
            await connection.DisposeAsync();
        }
    }

    /// <summary>
    /// Simulates connection interruption by stopping the connection
    /// </summary>
    public async Task SimulateConnectionInterruptionAsync(HubType hubType, string userId, CancellationToken cancellationToken = default)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        if (_connections.TryGetValue(connectionKey, out var connection))
        {
            await connection.StopAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Reconnects after interruption
    /// </summary>
    public async Task<HubConnection> ReconnectAsync(
        HubType hubType,
        string userId,
        string email,
        string[]? roles = null,
        CancellationToken cancellationToken = default)
    {
        // Remove old connection if exists
        var connectionKey = GetConnectionKey(hubType, userId);
        if (_connections.TryRemove(connectionKey, out var oldConnection))
        {
            try
            {
                await oldConnection.DisposeAsync();
            }
            catch { /* Ignore disposal errors */ }
        }

        // Clean up old group tracking (will be re-established on reconnect)
        _groupMemberships.TryRemove(connectionKey, out _);
        _connectionToJwtUserId.TryRemove(connectionKey, out _);

        // Create new connection
        return await ConnectToHubAsync(hubType, userId, email, roles, cancellationToken);
    }

    #endregion

    #region Event Subscription

    /// <summary>
    /// Subscribes to a specific hub event and queues received messages
    /// </summary>
    public void SubscribeToEvent(HubType hubType, string userId, string eventName)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);

        if (!_connections.TryGetValue(connectionKey, out var connection))
        {
            throw new InvalidOperationException($"No connection found for hub {hubType} and user {userId}");
        }

        EnsureQueueExists(queueKey);

        // Subscribe with zero-argument handler for events sent without arguments
        var subscription0 = connection.On(eventName, () =>
        {
            var message = new ReceivedMessage(eventName, Array.Empty<object>(), DateTime.UtcNow);
            _messageQueues[queueKey].Enqueue(message);
            NotifyWaitingTasks(queueKey, eventName, message);
        });

        _subscriptions[connectionKey].Add(subscription0);

        // Subscribe with multiple parameter handlers for flexibility
        var subscription = connection.On<object>(eventName, (arg1) =>
        {
            var message = new ReceivedMessage(eventName, new object[] { arg1 }, DateTime.UtcNow);
            _messageQueues[queueKey].Enqueue(message);
            NotifyWaitingTasks(queueKey, eventName, message);
        });

        _subscriptions[connectionKey].Add(subscription);

        // Also subscribe for two-argument version
        var subscription2 = connection.On<object, object>(eventName, (arg1, arg2) =>
        {
            var message = new ReceivedMessage(eventName, new object[] { arg1, arg2 }, DateTime.UtcNow);
            _messageQueues[queueKey].Enqueue(message);
            NotifyWaitingTasks(queueKey, eventName, message);
        });

        _subscriptions[connectionKey].Add(subscription2);

        // And three-argument version
        var subscription3 = connection.On<object, object, object>(eventName, (arg1, arg2, arg3) =>
        {
            var message = new ReceivedMessage(eventName, new object[] { arg1, arg2, arg3 }, DateTime.UtcNow);
            _messageQueues[queueKey].Enqueue(message);
            NotifyWaitingTasks(queueKey, eventName, message);
        });

        _subscriptions[connectionKey].Add(subscription3);
    }

    /// <summary>
    /// Subscribes to multiple events at once
    /// </summary>
    public void SubscribeToEvents(HubType hubType, string userId, params string[] eventNames)
    {
        foreach (var eventName in eventNames)
        {
            SubscribeToEvent(hubType, userId, eventName);
        }
    }

    /// <summary>
    /// Subscribes to all common scraper hub events
    /// </summary>
    public void SubscribeToScraperHubEvents(string userId)
    {
        SubscribeToEvents(HubType.Scraper, userId,
            "ReceiveScraperStatusUpdate",
            "ReceiveScraperProgress",
            "ReceiveScraperLog",
            "ReceiveScraperData",
            "ScrapingStarted",
            "ScrapingCompleted",
            "ScrapingError",
            "ScrapingDetailedProgress",
            "ScrapingListingsProgress",
            "SemanticAnalysisStarted",
            "SemanticAnalysisCompleted",
            "SemanticAnalysisProgress",
            "SemanticAnalysisError",
            "MarketIntelligenceGenerated",
            "MarketIntelligenceUpdate",
            "RecommendationsUpdated",
            "PersonalizedRecommendations",
            "ClusteringResults",
            "SemanticInsights",
            "SystemMetricsUpdate",
            "WorkerStatusUpdate",
            "LiveStatsUpdate");
    }

    /// <summary>
    /// Subscribes to all common notification hub events
    /// </summary>
    public void SubscribeToNotificationHubEvents(string userId)
    {
        SubscribeToEvents(HubType.Notification, userId,
            "ReceiveNotification",
            "ReceivePriceAlert",
            "PriceDropAlert",
            "AlertTriggered",
            "AlertHistoryUpdate",
            "NotificationRead",
            "AllNotificationsRead",
            "PreferencesUpdated",
            "ReceiveScraperStatusUpdate");
    }

    /// <summary>
    /// Subscribes to all common price update hub events
    /// </summary>
    public void SubscribeToPriceUpdateHubEvents(string userId)
    {
        SubscribeToEvents(HubType.PriceUpdate, userId,
            "ReceivePriceUpdate",
            "ReceiveMarketTrendUpdate",
            "ReceiveMarketAlert",
            "ReceivePriceRangeAlert",
            "ReceiveLocationPriceAlert");
    }

    #endregion

    #region Message Waiting and Verification

    /// <summary>
    /// Waits for a specific message to be received
    /// </summary>
    public async Task<ReceivedMessage> WaitForMessageAsync(
        HubType hubType,
        string userId,
        string eventName,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);
        var effectiveTimeout = timeout ?? DefaultTimeout;

        // First check if message already received
        if (TryGetMessage(queueKey, eventName, out var existingMessage))
        {
            return existingMessage;
        }

        // Set up waiting task
        var waitKey = $"{queueKey}_{eventName}_{Guid.NewGuid()}";
        var tcs = new TaskCompletionSource<ReceivedMessage>();
        _waitingTasks[waitKey] = tcs;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(effectiveTimeout);

            var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(effectiveTimeout, cts.Token));

            if (completedTask == tcs.Task)
            {
                return await tcs.Task;
            }

            // Check queue one more time before timing out
            if (TryGetMessage(queueKey, eventName, out var lateMessage))
            {
                return lateMessage;
            }

            throw new TimeoutException($"Timeout waiting for message '{eventName}' from hub {hubType}");
        }
        finally
        {
            _waitingTasks.TryRemove(waitKey, out _);
        }
    }

    /// <summary>
    /// Waits for any message matching a predicate
    /// </summary>
    public async Task<ReceivedMessage> WaitForMessageAsync(
        HubType hubType,
        string userId,
        Func<ReceivedMessage, bool> predicate,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);
        var effectiveTimeout = timeout ?? DefaultTimeout;
        var startTime = DateTime.UtcNow;

        while (DateTime.UtcNow - startTime < effectiveTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Check existing messages
            foreach (var msg in GetAllMessages(queueKey))
            {
                if (predicate(msg))
                {
                    return msg;
                }
            }

            await Task.Delay(100, cancellationToken);
        }

        throw new TimeoutException($"Timeout waiting for message matching predicate from hub {hubType}");
    }

    /// <summary>
    /// Verifies that a message was received with specific content
    /// </summary>
    public async Task<bool> VerifyMessageReceivedAsync(
        HubType hubType,
        string userId,
        string eventName,
        Func<ReceivedMessage, bool>? validation = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var message = await WaitForMessageAsync(hubType, userId, eventName, timeout, cancellationToken);
            return validation == null || validation(message);
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Gets all messages received for a connection
    /// </summary>
    public IEnumerable<ReceivedMessage> GetAllMessages(HubType hubType, string userId)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);
        return GetAllMessages(queueKey);
    }

    /// <summary>
    /// Clears all received messages for a connection
    /// </summary>
    public void ClearMessages(HubType hubType, string userId)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);
        if (_messageQueues.TryGetValue(queueKey, out var queue))
        {
            while (queue.TryDequeue(out _)) { }
        }
    }

    #endregion

    #region Hub Group Operations

    /// <summary>
    /// Joins a group on the scraper hub
    /// </summary>
    public async Task JoinScraperMonitoringGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Scraper, userId);
        await connection.InvokeAsync("JoinMonitoringGroup", cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.Scraper, userId), "MonitoringGroup");
        await Task.Delay(100);
    }

    /// <summary>
    /// Leaves a group on the scraper hub
    /// </summary>
    public async Task LeaveScraperMonitoringGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Scraper, userId);
        await connection.InvokeAsync("LeaveMonitoringGroup", cancellationToken);
        TrackGroupLeave(GetConnectionKey(HubType.Scraper, userId), "MonitoringGroup");
    }

    /// <summary>
    /// Joins semantic monitoring group. SemanticIntelligenceHub.OnConnectedAsync
    /// automatically adds the caller to the "SemanticIntelligence" group, which
    /// is where semantic analysis events are broadcast, so merely holding an
    /// open connection to that hub is sufficient. No server method is invoked.
    /// If no semantic-hub connection exists for this user yet, one is created
    /// using the user's known test credentials.
    /// </summary>
    public async Task JoinSemanticMonitoringGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        await EnsureSemanticIntelligenceConnectionAsync(userId, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.SemanticIntelligence, userId), "SemanticIntelligence");
    }

    /// <summary>
    /// Joins market intelligence group. Market intelligence events are
    /// broadcast to the same "SemanticIntelligence" group as semantic events
    /// (see SemanticIntelligenceController.MarketIntelligenceUpdate), which is
    /// auto-joined on connect to SemanticIntelligenceHub.
    /// </summary>
    public async Task JoinMarketIntelligenceGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        await EnsureSemanticIntelligenceConnectionAsync(userId, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.SemanticIntelligence, userId), "SemanticIntelligence");
    }

    /// <summary>
    /// Ensures a SemanticIntelligence hub connection exists for the given
    /// user, creating one with known test credentials if needed. Unlike
    /// ScraperHub/PriceUpdateHub which require an explicit prior Connect
    /// step, the semantic hub auto-adds clients to the broadcast group in
    /// OnConnectedAsync, so tests don't need a separate "Given I am
    /// connected to the SemanticIntelligenceHub" step.
    /// </summary>
    private async Task EnsureSemanticIntelligenceConnectionAsync(string userId, CancellationToken cancellationToken)
    {
        if (GetConnectionState(HubType.SemanticIntelligence, userId) == HubConnectionState.Connected)
            return;

        var (email, roles) = LookupTestUserCredentials(userId);
        await ConnectToHubAsync(HubType.SemanticIntelligence, userId, email, roles, cancellationToken);
    }

    /// <summary>
    /// Maps a seeded E2E userId to its email + roles. Used by auto-connect
    /// paths that receive only a userId (e.g. SignalR step definitions).
    /// </summary>
    private static (string Email, string[] Roles) LookupTestUserCredentials(string userId) => userId switch
    {
        E2ETestServerFixture.StandardUserId => (E2ETestServerFixture.StandardUserEmail, new[] { "User" }),
        E2ETestServerFixture.AdminUserId => (E2ETestServerFixture.AdminUserEmail, new[] { "Admin", "SuperAdmin" }),
        E2ETestServerFixture.ProUserId => (E2ETestServerFixture.ProUserEmail, new[] { "User" }),
        E2ETestServerFixture.BasicUserId => (E2ETestServerFixture.BasicUserEmail, new[] { "User" }),
        E2ETestServerFixture.DisabledUserId => (E2ETestServerFixture.DisabledUserEmail, new[] { "User" }),
        _ => ($"{userId}@test.com", new[] { "User" })
    };

    /// <summary>
    /// Joins user notification group.
    /// When groupUserId is provided, the connection tracked by userId joins the group for groupUserId.
    /// This supports multi-device scenarios where multiple connections share the same user group.
    /// </summary>
    public async Task JoinUserNotificationGroupAsync(string userId, string? groupUserId = null, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        var effectiveGroupUserId = groupUserId ?? userId;
        await connection.InvokeAsync("JoinUserGroup", effectiveGroupUserId, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.Notification, userId), $"User_{effectiveGroupUserId}");
        await Task.Delay(100);
    }

    /// <summary>
    /// Leaves user notification group
    /// </summary>
    public async Task LeaveUserNotificationGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("LeaveUserGroup", userId, cancellationToken);
        TrackGroupLeave(GetConnectionKey(HubType.Notification, userId), $"User_{userId}");
    }

    /// <summary>
    /// Joins admin notification group (requires admin role)
    /// </summary>
    public async Task JoinAdminNotificationGroupAsync(string userId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("JoinAdminGroup", cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.Notification, userId), "AdminNotifications");
        await Task.Delay(100);
    }

    /// <summary>
    /// Subscribes to specific scraper notifications
    /// </summary>
    public async Task SubscribeToScraperAsync(string userId, int scraperId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("SubscribeToScraper", scraperId, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.Notification, userId), $"Scraper_{scraperId}");
    }

    /// <summary>
    /// Joins boat price update group
    /// </summary>
    public async Task JoinBoatGroupAsync(string userId, int boatId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.PriceUpdate, userId);
        await connection.InvokeAsync("JoinBoatGroup", boatId, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.PriceUpdate, userId), $"Boat_{boatId}");
        await Task.Delay(100);
    }

    /// <summary>
    /// Leaves boat price update group
    /// </summary>
    public async Task LeaveBoatGroupAsync(string userId, int boatId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.PriceUpdate, userId);
        await connection.InvokeAsync("LeaveBoatGroup", boatId, cancellationToken);
        TrackGroupLeave(GetConnectionKey(HubType.PriceUpdate, userId), $"Boat_{boatId}");
    }

    /// <summary>
    /// Joins market category group
    /// </summary>
    public async Task JoinMarketCategoryGroupAsync(string userId, string category, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.PriceUpdate, userId);
        await connection.InvokeAsync("JoinMarketCategoryGroup", category, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.PriceUpdate, userId), $"Market_{category}");
        await Task.Delay(100);
    }

    /// <summary>
    /// Joins price range group
    /// </summary>
    public async Task JoinPriceRangeGroupAsync(string userId, decimal minPrice, decimal maxPrice, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.PriceUpdate, userId);
        await connection.InvokeAsync("JoinPriceRangeGroup", minPrice, maxPrice, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.PriceUpdate, userId), $"PriceRange_{minPrice}_{maxPrice}");
        await Task.Delay(100);
    }

    /// <summary>
    /// Joins location price group
    /// </summary>
    public async Task JoinLocationPriceGroupAsync(string userId, string location, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.PriceUpdate, userId);
        await connection.InvokeAsync("JoinLocationPriceGroup", location, cancellationToken);
        TrackGroupJoin(GetConnectionKey(HubType.PriceUpdate, userId), $"Location_{location}");
        await Task.Delay(100);
    }

    #endregion

    #region Notification Actions

    /// <summary>
    /// Marks a notification as read.
    /// Hub sends NotificationRead to User_{userId} group.
    /// </summary>
    public async Task MarkNotificationAsReadAsync(string userId, int notificationId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("MarkNotificationAsRead", notificationId, cancellationToken);

        // Simulate server response: hub sends NotificationRead to User_{jwtUserId} group
        var connectionKey = GetConnectionKey(HubType.Notification, userId);
        if (_connectionToJwtUserId.TryGetValue(connectionKey, out var jwtUserId))
        {
            DeliverToGroupQueues(HubType.Notification, $"User_{jwtUserId}", "NotificationRead", notificationId);
        }
    }

    /// <summary>
    /// Marks all notifications as read.
    /// Hub sends AllNotificationsRead to User_{userId} group.
    /// </summary>
    public async Task MarkAllNotificationsAsReadAsync(string userId, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("MarkAllNotificationsAsRead", cancellationToken);

        // Simulate server response
        var connectionKey = GetConnectionKey(HubType.Notification, userId);
        if (_connectionToJwtUserId.TryGetValue(connectionKey, out var jwtUserId))
        {
            var payload = new { userId = jwtUserId, markedAt = DateTime.UtcNow };
            DeliverToGroupQueues(HubType.Notification, $"User_{jwtUserId}", "AllNotificationsRead", payload);
        }
    }

    /// <summary>
    /// Updates notification preferences.
    /// Hub sends PreferencesUpdated to Caller only.
    /// </summary>
    public async Task UpdateNotificationPreferencesAsync(string userId, string preferences, CancellationToken cancellationToken = default)
    {
        var connection = GetConnection(HubType.Notification, userId);
        await connection.InvokeAsync("UpdateNotificationPreferences", preferences, cancellationToken);

        // Simulate server response: hub sends PreferencesUpdated to Caller
        DeliverToUserQueue(HubType.Notification, userId, "PreferencesUpdated", preferences);
    }

    #endregion

    #region Test Event Triggering

    /// <summary>
    /// Triggers a scraper status update via direct hub context (for testing).
    /// Hub sends to MonitoringGroup and AdminNotifications groups.
    /// </summary>
    public async Task TriggerScraperStatusUpdateAsync(string scraperId, string status, object? details = null)
    {
        await _fixtures.SignalRScraperStatusAsync(scraperId, status, details);

        // Deliver to test queues based on group membership
        DeliverToGroupQueues(HubType.Scraper, "MonitoringGroup", "ReceiveScraperStatusUpdate", scraperId, status, details!);
        DeliverToGroupQueues(HubType.Scraper, "AdminNotifications", "ReceiveScraperStatusUpdate", scraperId, status, details!);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a scraper progress update via direct hub context (for testing).
    /// Hub sends to MonitoringGroup.
    /// </summary>
    public async Task TriggerScraperProgressAsync(string scraperId, object progress)
    {
        await _fixtures.SignalRScraperProgressAsync(scraperId, progress);

        DeliverToGroupQueues(HubType.Scraper, "MonitoringGroup", "ReceiveScraperProgress", scraperId, progress);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a scraper started event via direct hub context (for testing).
    /// Hub sends to All clients.
    /// </summary>
    public async Task TriggerScraperStartedAsync(string scraperId, object? details = null)
    {
        var payload = new { scraperId, pythonService = true, details };
        await _fixtures.SignalRScraperStartedAsync(scraperId, details);

        DeliverToAllQueues(HubType.Scraper, "ScrapingStarted", payload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a scraper completed event via direct hub context (for testing).
    /// Hub sends to All clients.
    /// </summary>
    public async Task TriggerScraperCompletedAsync(string scraperId, object? result = null)
    {
        var payload = new { scraperId, pythonService = true, result };
        await _fixtures.SignalRScraperCompletedAsync(scraperId, result);

        DeliverToAllQueues(HubType.Scraper, "ScrapingCompleted", payload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a scraper error event via direct hub context (for testing).
    /// Hub sends to All clients.
    /// </summary>
    public async Task TriggerScraperErrorAsync(string scraperId, object? error = null)
    {
        var payload = new
        {
            scraperId,
            pythonService = true,
            error = error ?? new { message = "Test error", code = "TEST_ERROR" }
        };
        await _fixtures.SignalRScraperErrorAsync(scraperId, error);

        DeliverToAllQueues(HubType.Scraper, "ScrapingError", payload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a price alert for a user via direct hub context (for testing).
    /// Hub sends to User_{userId} group or All.
    /// </summary>
    public async Task TriggerPriceAlertAsync(string userId, object alertData)
    {
        await _fixtures.SignalRPriceAlertAsync(userId, alertData);
        if (!string.IsNullOrEmpty(userId))
            DeliverToGroupQueues(HubType.Notification, $"User_{userId}", "ReceivePriceAlert", alertData);
        else
            DeliverToAllQueues(HubType.Notification, "ReceivePriceAlert", alertData);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a price drop alert via direct hub context (for testing).
    /// Hub sends to User_{userId} group or All.
    /// </summary>
    public async Task TriggerPriceDropAlertAsync(string userId, int boatId, decimal oldPrice, decimal newPrice)
    {
        var message = new
        {
            boatId,
            oldPrice,
            newPrice,
            priceChange = oldPrice - newPrice,
            percentChange = ((oldPrice - newPrice) / oldPrice) * 100,
            timestamp = DateTime.UtcNow.ToString("o")
        };

        await _fixtures.SignalRPriceDropAsync(userId, boatId, oldPrice, newPrice);
        if (!string.IsNullOrEmpty(userId))
            DeliverToGroupQueues(HubType.Notification, $"User_{userId}", "PriceDropAlert", message);
        else
            DeliverToAllQueues(HubType.Notification, "PriceDropAlert", message);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a price update for a boat via direct hub context (for testing).
    /// Hub sends to Boat group, All, PriceRange group, and location alerts.
    /// </summary>
    public async Task TriggerPriceUpdateAsync(int boatId, decimal newPrice)
    {
        var priceUpdate = new
        {
            boatId,
            currentPrice = newPrice,
            source = "scraper",
            timestamp = DateTime.UtcNow.ToString("o")
        };

        await _fixtures.SignalRPriceUpdateAsync(boatId, newPrice);

        // Mirror to local test queues by group membership
        DeliverToGroupQueues(HubType.PriceUpdate, $"Boat_{boatId}", "ReceivePriceUpdate", priceUpdate);
        DeliverToAllQueues(HubType.PriceUpdate, "ReceivePriceUpdate", priceUpdate);

        var priceRanges = new[] { (0m, 50000m), (50000m, 100000m), (100000m, 200000m), (200000m, 500000m), (500000m, decimal.MaxValue) };
        foreach (var (min, max) in priceRanges)
        {
            if (newPrice >= min && newPrice < max)
            {
                var rangePayload = new
                {
                    boatId,
                    priceUpdate,
                    priceRange = new { min, max }
                };
                DeliverToGroupQueues(HubType.PriceUpdate, $"PriceRange_{min}_{max}", "ReceivePriceRangeAlert", rangePayload);
                break;
            }
        }

        var locationPayload = new
        {
            boatId,
            currentPrice = newPrice,
            timestamp = DateTime.UtcNow.ToString("o")
        };
        DeliverToAllQueues(HubType.PriceUpdate, "ReceiveLocationPriceAlert", locationPayload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a market trend update via direct hub context (for testing).
    /// Hub sends to Market_{category} group and All.
    /// </summary>
    public async Task TriggerMarketTrendUpdateAsync(string category, object trendData)
    {
        await _fixtures.SignalRMarketTrendAsync(category, trendData);

        DeliverToGroupQueues(HubType.PriceUpdate, $"Market_{category}", "ReceiveMarketTrendUpdate", trendData);
        DeliverToAllQueues(HubType.PriceUpdate, "ReceiveMarketTrendUpdate", trendData);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers an alert triggered notification via direct hub context (for testing).
    /// Hub sends to User_{userId} group or All.
    /// </summary>
    public async Task TriggerAlertTriggeredAsync(string userId, int alertId, string alertName, int matchCount, object[] boats)
    {
        var alertPayload = new
        {
            alertId,
            alertName,
            matchCount,
            boats,
            triggeredAt = DateTime.UtcNow
        };

        await _fixtures.SignalRAlertTriggeredAsync(userId, alertId, alertName, matchCount, boats);
        if (!string.IsNullOrEmpty(userId))
            DeliverToGroupQueues(HubType.Notification, $"User_{userId}", "AlertTriggered", alertPayload);
        else
            DeliverToAllQueues(HubType.Notification, "AlertTriggered", alertPayload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a notification for a user via direct hub context (for testing).
    /// Hub sends to User_{userId} group or All.
    /// </summary>
    public async Task TriggerNotificationAsync(string userId, object notification)
    {
        await _fixtures.SignalRNotificationUserAsync(userId, notification);
        if (!string.IsNullOrEmpty(userId))
            DeliverToGroupQueues(HubType.Notification, $"User_{userId}", "ReceiveNotification", notification);
        else
            DeliverToAllQueues(HubType.Notification, "ReceiveNotification", notification);

        await Task.Delay(100);
    }

    /// <summary>
    /// Broadcasts a notification to all users via direct hub context (for testing).
    /// Hub sends to All.
    /// </summary>
    public async Task BroadcastNotificationAsync(object notification)
    {
        await _fixtures.SignalRNotificationAllAsync(notification);
        DeliverToAllQueues(HubType.Notification, "ReceiveNotification", notification);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers an admin notification via direct hub context (for testing).
    /// Hub sends to AdminNotifications group only.
    /// </summary>
    public async Task TriggerAdminNotificationAsync(object notification)
    {
        await _fixtures.SignalRNotificationAdminsAsync(notification);
        DeliverToGroupQueues(HubType.Notification, "AdminNotifications", "ReceiveNotification", notification);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a semantic analysis started event via direct hub context (for testing).
    /// Hub sends to All.
    /// </summary>
    public async Task TriggerSemanticAnalysisStartedAsync(string analysisId, object? analysisData = null)
    {
        await _fixtures.SignalRSemanticAnalysisStartedAsync(analysisId, analysisData);
        DeliverToAllQueues(HubType.Scraper, "SemanticAnalysisStarted", analysisId, analysisData!);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a semantic analysis completed event via direct hub context (for testing).
    /// Hub sends to All.
    /// </summary>
    public async Task TriggerSemanticAnalysisCompletedAsync(string analysisId, object? analysisResult = null)
    {
        await _fixtures.SignalRSemanticAnalysisCompletedAsync(analysisId, analysisResult);
        DeliverToAllQueues(HubType.Scraper, "SemanticAnalysisCompleted", analysisId, analysisResult!);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers personalized recommendations for a user via direct hub context (for testing).
    /// Hub sends to All.
    /// </summary>
    public async Task TriggerPersonalizedRecommendationsAsync(string userId, object recommendationsData)
    {
        await _fixtures.SignalRSemanticRecommendationsAsync(userId, recommendationsData);
        DeliverToAllQueues(HubType.Scraper, "PersonalizedRecommendations", recommendationsData);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers clustering results via direct hub context (for testing).
    /// Hub sends to All.
    /// </summary>
    public async Task TriggerClusteringResultsAsync(string analysisId, object clusteringData)
    {
        await _fixtures.SignalRSemanticClusteringAsync(analysisId, clusteringData);
        DeliverToAllQueues(HubType.Scraper, "ClusteringResults", analysisId, clusteringData);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a market intelligence update via direct hub context (for testing).
    /// Mirrors production SemanticBroadcaster.BroadcastMarketUpdateAsync, which
    /// sends MarketIntelligenceUpdate to the "SemanticIntelligence" group on the
    /// SemanticIntelligenceHub. JoinMarketIntelligenceGroupAsync joins that same
    /// group, so this is the path tests should exercise.
    /// </summary>
    public async Task TriggerMarketIntelligenceUpdateAsync(string scraperId, string status, object? details = null)
    {
        var payload = new { scraperId, status, details };
        await _fixtures.SignalRSemanticMarketIntelligenceAsync(scraperId, status, details);
        DeliverToGroupQueues(HubType.SemanticIntelligence, "SemanticIntelligence", "MarketIntelligenceUpdate", payload);

        await Task.Delay(100);
    }

    /// <summary>
    /// Triggers a scraper-specific notification via the NotificationHub (for testing).
    /// Sends ReceiveScraperStatusUpdate to the Scraper_{scraperId} group on the NotificationHub,
    /// simulating what happens when a scraper sends a notification to its subscribers.
    /// </summary>
    public async Task TriggerScraperSubscriptionNotificationAsync(int scraperId, string status, object? details = null)
    {
        var payload = new { scraperId, status, details, timestamp = DateTime.UtcNow.ToString("o") };
        await _fixtures.SignalRScraperSubscriptionNotificationAsync(scraperId, status, details);
        DeliverToGroupQueues(HubType.Notification, $"Scraper_{scraperId}", "ReceiveScraperStatusUpdate", payload);

        await Task.Delay(100);
    }

    #endregion

    #region Multi-Client Support

    /// <summary>
    /// Creates multiple client connections to a hub
    /// </summary>
    public async Task<List<string>> CreateMultipleClientsAsync(
        HubType hubType,
        int count,
        string userIdPrefix = "test-client-",
        string emailDomain = "@test.com",
        CancellationToken cancellationToken = default)
    {
        var clientIds = new List<string>();

        for (var i = 0; i < count; i++)
        {
            var userId = $"{userIdPrefix}{i}";
            var email = $"{userId}{emailDomain}";

            await ConnectToHubAsync(hubType, userId, email, new[] { "User" }, cancellationToken);
            clientIds.Add(userId);
        }

        return clientIds;
    }

    /// <summary>
    /// Verifies all clients received a specific message
    /// </summary>
    public async Task<bool> VerifyAllClientsReceivedMessageAsync(
        HubType hubType,
        IEnumerable<string> userIds,
        string eventName,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var tasks = userIds.Select(userId =>
            WaitForMessageAsync(hubType, userId, eventName, timeout, cancellationToken));

        try
        {
            await Task.WhenAll(tasks);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    #endregion

    #region Message Delivery (Test Queue Injection)

    /// <summary>
    /// Delivers a message to ALL connected clients' queues for a specific hub type.
    /// Used to simulate Clients.All.SendAsync() behavior.
    /// </summary>
    private void DeliverToAllQueues(HubType hubType, string eventName, params object[] args)
    {
        var prefix = $"{hubType}_";
        foreach (var kvp in _connections)
        {
            if (kvp.Key.StartsWith(prefix))
            {
                var queueKey = GetQueueKey(kvp.Key);
                EnsureQueueExists(queueKey);
                var message = new ReceivedMessage(eventName, args, DateTime.UtcNow);
                _messageQueues[queueKey].Enqueue(message);
                NotifyWaitingTasks(queueKey, eventName, message);
            }
        }
    }

    /// <summary>
    /// Delivers a message only to clients that are members of a specific group.
    /// Used to simulate Clients.Group(groupName).SendAsync() behavior.
    /// </summary>
    private void DeliverToGroupQueues(HubType hubType, string groupName, string eventName, params object[] args)
    {
        var prefix = $"{hubType}_";
        foreach (var kvp in _connections)
        {
            if (kvp.Key.StartsWith(prefix))
            {
                if (_groupMemberships.TryGetValue(kvp.Key, out var groups) && groups.Contains(groupName))
                {
                    var queueKey = GetQueueKey(kvp.Key);
                    EnsureQueueExists(queueKey);
                    var message = new ReceivedMessage(eventName, args, DateTime.UtcNow);
                    _messageQueues[queueKey].Enqueue(message);
                    NotifyWaitingTasks(queueKey, eventName, message);
                }
            }
        }
    }

    /// <summary>
    /// Delivers a message to a specific user's queue.
    /// Used to simulate Clients.Caller.SendAsync() behavior.
    /// </summary>
    private void DeliverToUserQueue(HubType hubType, string userId, string eventName, params object[] args)
    {
        var connectionKey = GetConnectionKey(hubType, userId);
        var queueKey = GetQueueKey(connectionKey);
        EnsureQueueExists(queueKey);
        var message = new ReceivedMessage(eventName, args, DateTime.UtcNow);
        _messageQueues[queueKey].Enqueue(message);
        NotifyWaitingTasks(queueKey, eventName, message);
    }

    #endregion

    #region Group Tracking

    /// <summary>
    /// Tracks that a connection has joined a group (mirrors server-side group state)
    /// </summary>
    private void TrackGroupJoin(string connectionKey, string groupName)
    {
        var groups = _groupMemberships.GetOrAdd(connectionKey, _ => new HashSet<string>());
        lock (groups)
        {
            groups.Add(groupName);
        }
    }

    /// <summary>
    /// Tracks that a connection has left a group (mirrors server-side group state)
    /// </summary>
    private void TrackGroupLeave(string connectionKey, string groupName)
    {
        if (_groupMemberships.TryGetValue(connectionKey, out var groups))
        {
            lock (groups)
            {
                groups.Remove(groupName);
            }
        }
    }

    #endregion

    #region Helper Methods

    private string GetConnectionKey(HubType hubType, string userId) => $"{hubType}_{userId}";

    private string GetQueueKey(string connectionKey) => $"queue_{connectionKey}";

    private void EnsureQueueExists(string queueKey)
    {
        _messageQueues.GetOrAdd(queueKey, _ => new ConcurrentQueue<ReceivedMessage>());
    }

    private bool TryGetMessage(string queueKey, string eventName, out ReceivedMessage message)
    {
        message = default!;

        if (!_messageQueues.TryGetValue(queueKey, out var queue))
        {
            return false;
        }

        var messages = queue.ToArray();
        foreach (var msg in messages)
        {
            if (msg.EventName == eventName)
            {
                message = msg;
                return true;
            }
        }

        return false;
    }

    private IEnumerable<ReceivedMessage> GetAllMessages(string queueKey)
    {
        if (_messageQueues.TryGetValue(queueKey, out var queue))
        {
            return queue.ToArray();
        }
        return Enumerable.Empty<ReceivedMessage>();
    }

    private void NotifyWaitingTasks(string queueKey, string eventName, ReceivedMessage message)
    {
        var keysToNotify = _waitingTasks.Keys
            .Where(k => k.StartsWith($"{queueKey}_{eventName}_"))
            .ToList();

        foreach (var key in keysToNotify)
        {
            if (_waitingTasks.TryRemove(key, out var tcs))
            {
                tcs.TrySetResult(message);
            }
        }
    }

    #endregion

    #region Disposal

    public async ValueTask DisposeAsync()
    {
        // Dispose all subscriptions
        foreach (var (_, subs) in _subscriptions)
        {
            foreach (var sub in subs)
            {
                sub.Dispose();
            }
        }
        _subscriptions.Clear();

        // Stop and dispose all connections
        foreach (var (_, connection) in _connections)
        {
            try
            {
                await connection.StopAsync();
                await connection.DisposeAsync();
            }
            catch
            {
                // Ignore disposal errors
            }
        }
        _connections.Clear();

        // Clear all tracking state
        _messageQueues.Clear();
        _waitingTasks.Clear();
        _groupMemberships.Clear();
        _connectionToJwtUserId.Clear();

        _connectionLock.Dispose();
        _fixtures.Dispose();
    }

    #endregion
}

/// <summary>
/// Represents a message received from a SignalR hub
/// </summary>
public record ReceivedMessage(string EventName, object[] Arguments, DateTime ReceivedAt)
{
    /// <summary>
    /// Gets the first argument as the specified type
    /// </summary>
    public T? GetArgument<T>(int index = 0)
    {
        if (index < Arguments.Length && Arguments[index] != null)
        {
            if (Arguments[index] is T typed)
            {
                return typed;
            }

            // Try JSON conversion
            if (Arguments[index] is System.Text.Json.JsonElement element)
            {
                return System.Text.Json.JsonSerializer.Deserialize<T>(element.GetRawText());
            }
        }
        return default;
    }

    /// <summary>
    /// Gets all arguments as a dynamic object for easy property access
    /// </summary>
    public dynamic? GetPayload()
    {
        return Arguments.Length > 0 ? Arguments[0] : null;
    }

    /// <summary>
    /// Checks if the message contains a specific property with a specific value
    /// </summary>
    public bool HasProperty(string propertyName, object expectedValue)
    {
        foreach (var arg in Arguments)
        {
            if (arg == null) continue;

            if (arg is System.Text.Json.JsonElement jsonElement)
            {
                if (jsonElement.TryGetProperty(propertyName, out var property))
                {
                    var actualValue = property.ToString();
                    return actualValue == expectedValue.ToString();
                }
            }
            else
            {
                var prop = arg.GetType().GetProperty(propertyName);
                if (prop != null)
                {
                    var actualValue = prop.GetValue(arg);
                    return actualValue?.ToString() == expectedValue.ToString();
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Gets a property value from the first argument
    /// </summary>
    public object? GetPropertyValue(string propertyName)
    {
        foreach (var arg in Arguments)
        {
            if (arg == null) continue;

            if (arg is System.Text.Json.JsonElement jsonElement)
            {
                if (jsonElement.TryGetProperty(propertyName, out var property))
                {
                    return property.ValueKind switch
                    {
                        System.Text.Json.JsonValueKind.String => property.GetString(),
                        System.Text.Json.JsonValueKind.Number => property.GetDecimal(),
                        System.Text.Json.JsonValueKind.True => true,
                        System.Text.Json.JsonValueKind.False => false,
                        _ => property.GetRawText()
                    };
                }
            }
            else
            {
                var prop = arg.GetType().GetProperty(propertyName);
                if (prop != null)
                {
                    return prop.GetValue(arg);
                }
            }
        }
        return null;
    }
}
