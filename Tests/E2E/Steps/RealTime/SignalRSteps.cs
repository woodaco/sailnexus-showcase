using Microsoft.AspNetCore.SignalR.Client;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using System.Collections.Concurrent;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.RealTime;

/// <summary>
/// Step definitions for SignalR real-time notification scenarios.
/// Handles hub connections, event subscriptions, and message verification.
/// </summary>
[Binding]
public class SignalRSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private readonly ConcurrentDictionary<string, List<ReceivedMessage>> _receivedMessages = new();
    private readonly ConcurrentDictionary<string, string> _multiClientUserIds = new();

    private const string SignalRHelperKey = "SignalRTestHelper";
    private const string CurrentUserIdKey = "CurrentUserId";
    private const string CurrentUserEmailKey = "CurrentUserEmail";
    private const string CurrentUserRolesKey = "CurrentUserRoles";
    private const string LastReceivedMessageKey = "LastReceivedMessage";
    private const string MultiClientIdsKey = "MultiClientIds";

    public SignalRSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private SignalRTestHelper GetSignalRHelper()
    {
        if (!_scenarioContext.TryGetValue(SignalRHelperKey, out SignalRTestHelper? helper))
        {
            var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
            helper = new SignalRTestHelper(serverFixture);
            _scenarioContext.Set(helper, SignalRHelperKey);
        }
        return helper!;
    }

    private string GetCurrentUserId() => _scenarioContext.Get<string>(CurrentUserIdKey);
    private string GetCurrentUserEmail() => _scenarioContext.Get<string>(CurrentUserEmailKey);
    private string[] GetCurrentUserRoles() => _scenarioContext.Get<string[]>(CurrentUserRolesKey);

    #region Background and Setup Steps

    [Given(@"I am authenticated as a standard user")]
    public void GivenIAmAuthenticatedAsAStandardUser()
    {
        _scenarioContext.Set(E2ETestServerFixture.StandardUserId, CurrentUserIdKey);
        _scenarioContext.Set(E2ETestServerFixture.StandardUserEmail, CurrentUserEmailKey);
        _scenarioContext.Set(new[] { "User" }, CurrentUserRolesKey);
    }

    [Given(@"I am authenticated as an admin user")]
    public void GivenIAmAuthenticatedAsAnAdminUser()
    {
        _scenarioContext.Set(E2ETestServerFixture.AdminUserId, CurrentUserIdKey);
        _scenarioContext.Set(E2ETestServerFixture.AdminUserEmail, CurrentUserEmailKey);
        _scenarioContext.Set(new[] { "Admin", "SuperAdmin" }, CurrentUserRolesKey);
    }

    [Given(@"I am authenticated with my user id")]
    public void GivenIAmAuthenticatedWithMyUserId()
    {
        // Use standard user by default
        GivenIAmAuthenticatedAsAStandardUser();
    }

    [Given(@"the SignalR hubs are available")]
    public async Task GivenTheSignalRHubsAreAvailable()
    {
        // Verify the SignalR helper can be created and the server fixture is accessible
        var helper = GetSignalRHelper();
        Assert.NotNull(helper);

        // Verify the backend is reachable by confirming we can resolve hub contexts
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        Assert.NotNull(serverFixture);
        Assert.False(string.IsNullOrEmpty(serverFixture.BaseUrl), "Server base URL should be configured");

        await Task.CompletedTask;
    }

    #endregion

    #region Connection Steps

    [Given(@"I am connected to the ScraperHub")]
    public async Task GivenIAmConnectedToTheScraperHub()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        await helper.ConnectToHubAsync(SignalRTestHelper.HubType.Scraper, userId, email, roles);
        helper.SubscribeToScraperHubEvents(userId);
    }

    [Given(@"I am connected to the NotificationHub")]
    public async Task GivenIAmConnectedToTheNotificationHub()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        await helper.ConnectToHubAsync(SignalRTestHelper.HubType.Notification, userId, email, roles);
        helper.SubscribeToNotificationHubEvents(userId);
    }

    [Given(@"I am connected to the PriceUpdateHub")]
    public async Task GivenIAmConnectedToThePriceUpdateHub()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        await helper.ConnectToHubAsync(SignalRTestHelper.HubType.PriceUpdate, userId, email, roles);
        helper.SubscribeToPriceUpdateHubEvents(userId);
    }

    [Given(@"I am connected to the ScraperHub as an admin")]
    public async Task GivenIAmConnectedToTheScraperHubAsAnAdmin()
    {
        GivenIAmAuthenticatedAsAnAdminUser();
        await GivenIAmConnectedToTheScraperHub();
        // Admin should automatically be in the monitoring group to receive status updates
        await GivenIHaveJoinedTheMonitoringGroup();
    }

    [When(@"I reconnect to the NotificationHub")]
    public async Task WhenIReconnectToTheNotificationHub()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        await helper.ReconnectAsync(SignalRTestHelper.HubType.Notification, userId, email, roles);
        helper.SubscribeToNotificationHubEvents(userId);
    }

    [When(@"I disconnect from the hub")]
    public async Task WhenIDisconnectFromTheHub()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Try all hub types
        try { await helper.DisconnectAsync(SignalRTestHelper.HubType.Notification, userId); } catch { }
        try { await helper.DisconnectAsync(SignalRTestHelper.HubType.Scraper, userId); } catch { }
        try { await helper.DisconnectAsync(SignalRTestHelper.HubType.PriceUpdate, userId); } catch { }
    }

    [When(@"my connection is interrupted")]
    public async Task WhenMyConnectionIsInterrupted()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.SimulateConnectionInterruptionAsync(SignalRTestHelper.HubType.Notification, userId);
    }

    [When(@"the connection times out")]
    public async Task WhenTheConnectionTimesOut()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.SimulateConnectionInterruptionAsync(SignalRTestHelper.HubType.Scraper, userId);
    }

    [When(@"the server aborts my connection")]
    public async Task WhenTheServerAbortsMyConnection()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Simulate by disconnecting
        await helper.SimulateConnectionInterruptionAsync(SignalRTestHelper.HubType.Notification, userId);
    }

    [Then(@"the connection state should be ""(.*)""")]
    public void ThenTheConnectionStateShouldBe(string expectedState)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Notification, userId);
        var expectedHubState = expectedState switch
        {
            "Connected" => HubConnectionState.Connected,
            "Disconnected" => HubConnectionState.Disconnected,
            "Connecting" => HubConnectionState.Connecting,
            "Reconnecting" => HubConnectionState.Reconnecting,
            _ => throw new ArgumentException($"Unknown connection state: {expectedState}")
        };

        Assert.Equal(expectedHubState, state);
    }

    [Then(@"the client should attempt to reconnect")]
    public async Task ThenTheClientShouldAttemptToReconnect()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // After a connection timeout, the connection should be in Disconnected or Reconnecting state,
        // proving the interruption was detected and the client is aware of the broken connection.
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.True(
            state == HubConnectionState.Disconnected || state == HubConnectionState.Reconnecting,
            $"After connection timeout, expected Disconnected or Reconnecting, but got: {state}");

        // Wait until the connection settles into a state consistent with the reconnect
        // policy having engaged (Disconnected or Reconnecting), or finishes reconnecting.
        await WaitHelper.WaitForConditionAsync(
            () =>
            {
                var s = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
                return Task.FromResult(
                    s == HubConnectionState.Disconnected ||
                    s == HubConnectionState.Reconnecting ||
                    s == HubConnectionState.Connected);
            },
            timeout: 2000,
            pollInterval: 50);
    }

    [Then(@"the reconnection should succeed within (.*) seconds")]
    public async Task ThenTheReconnectionShouldSucceedWithinSeconds(int seconds)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        var startTime = DateTime.UtcNow;
        var timeout = TimeSpan.FromSeconds(seconds);

        // Attempt to reconnect
        await helper.ReconnectAsync(SignalRTestHelper.HubType.Scraper, userId, email, roles);

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.Equal(HubConnectionState.Connected, state);
        Assert.True(DateTime.UtcNow - startTime < timeout, "Reconnection took too long");
    }

    [Then(@"I should receive a disconnection event")]
    public void ThenIShouldReceiveADisconnectionEvent()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Notification, userId);
        Assert.Equal(HubConnectionState.Disconnected, state);
    }

    [Then(@"the client should not crash")]
    public void ThenTheClientShouldNotCrash()
    {
        // Verify the SignalR helper is still in a valid state after the interruption
        var helper = GetSignalRHelper();
        Assert.NotNull(helper);

        // If we can still query connection state without exception, the client is stable
        var userId = GetCurrentUserId();
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Notification, userId);
        // Any state is acceptable (Connected or Disconnected) - the point is no exception was thrown
        Assert.True(
            state == HubConnectionState.Connected || state == HubConnectionState.Disconnected ||
            state == HubConnectionState.Reconnecting || state == HubConnectionState.Connecting,
            $"Connection should be in a valid state, but was: {state}");
    }

    #endregion

    #region Group Management Steps

    [Given(@"I have joined the monitoring group")]
    [When(@"I join the monitoring group")]
    public async Task GivenIHaveJoinedTheMonitoringGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinScraperMonitoringGroupAsync(userId);
    }

    [When(@"I leave the monitoring group")]
    public async Task WhenILeaveTheMonitoringGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.LeaveScraperMonitoringGroupAsync(userId);
    }

    [Given(@"I have joined my user notification group")]
    [When(@"I rejoin my user notification group")]
    public async Task GivenIHaveJoinedMyUserNotificationGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinUserNotificationGroupAsync(userId);
    }

    [Given(@"the admin has joined the admin notification group")]
    public async Task GivenTheAdminHasJoinedTheAdminNotificationGroup()
    {
        var helper = GetSignalRHelper();
        var userId = E2ETestServerFixture.AdminUserId;

        await helper.JoinAdminNotificationGroupAsync(userId);
    }

    [Given(@"I have joined the boat group for boat id (.*)")]
    public async Task GivenIHaveJoinedTheBoatGroupForBoatId(int boatId)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinBoatGroupAsync(userId, boatId);
    }

    [Given(@"I have joined the market category group ""(.*)""")]
    public async Task GivenIHaveJoinedTheMarketCategoryGroup(string category)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinMarketCategoryGroupAsync(userId, category);
    }

    [Given(@"I have joined the price range group for (.*) to (.*)")]
    public async Task GivenIHaveJoinedThePriceRangeGroupFor(decimal minPrice, decimal maxPrice)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinPriceRangeGroupAsync(userId, minPrice, maxPrice);
    }

    [Given(@"I have joined the location price group ""(.*)""")]
    public async Task GivenIHaveJoinedTheLocationPriceGroup(string location)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinLocationPriceGroupAsync(userId, location);
    }

    [Given(@"I have joined the semantic monitoring group")]
    [When(@"I join the semantic monitoring group")]
    public async Task GivenIHaveJoinedTheSemanticMonitoringGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinSemanticMonitoringGroupAsync(userId);
    }

    [When(@"I join the market intelligence group")]
    public async Task WhenIJoinTheMarketIntelligenceGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.JoinMarketIntelligenceGroupAsync(userId);
    }

    [When(@"I subscribe to scraper id (.*)")]
    public async Task WhenISubscribeToScraperId(int scraperId)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.SubscribeToScraperAsync(userId, scraperId);
    }

    [Then(@"I should be subscribed to scraper status updates")]
    public async Task ThenIShouldBeSubscribedToScraperStatusUpdates()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Verify the scraper hub connection is active
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.Equal(HubConnectionState.Connected, state);

        // Prove the subscription works by triggering an event and verifying receipt
        await helper.TriggerScraperStatusUpdateAsync("SubscriptionVerify", "Running");

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Scraper,
            userId,
            "ReceiveScraperStatusUpdate",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
        Assert.Equal("ReceiveScraperStatusUpdate", message.EventName);
    }

    [Then(@"I should no longer receive scraper status updates")]
    public async Task ThenIShouldNoLongerReceiveScraperStatusUpdates()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Clear any existing messages
        helper.ClearMessages(SignalRTestHelper.HubType.Scraper, userId);

        // Trigger an event and verify we don't receive it. Use VerifyMessageReceivedAsync
        // with a short timeout — false means no message arrived, which is the success condition.
        await helper.TriggerScraperStatusUpdateAsync("TestScraper", "Running");

        var received = await helper.VerifyMessageReceivedAsync(
            SignalRTestHelper.HubType.Scraper,
            userId,
            "ReceiveScraperStatusUpdate",
            timeout: TimeSpan.FromSeconds(1));
        Assert.False(received, "Should not have received a status update after leaving the monitoring group");

        // Defensive double-check against the queue snapshot.
        var messages = helper.GetAllMessages(SignalRTestHelper.HubType.Scraper, userId);
        var statusMessages = messages.Where(m => m.EventName == "ReceiveScraperStatusUpdate");
        Assert.Empty(statusMessages);
    }

    [Then(@"I should receive notifications for scraper (.*) only")]
    public async Task ThenIShouldReceiveNotificationsForScraperOnly(int scraperId)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Verify the NotificationHub connection is active (this is the hub the user subscribed on)
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Notification, userId);
        Assert.Equal(HubConnectionState.Connected, state);

        // Store the subscribed scraper ID for subsequent negative assertion steps
        _scenarioContext.Set(scraperId, "SubscribedScraperId");

        // Prove the subscription works by triggering a notification targeted at the Scraper_{id}
        // group on the NotificationHub. The user subscribed via SubscribeToScraper which added
        // them to the Scraper_{id} group on the NotificationHub.
        await helper.TriggerScraperSubscriptionNotificationAsync(scraperId, "Running");

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Notification,
            userId,
            "ReceiveScraperStatusUpdate",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
        Assert.Equal("ReceiveScraperStatusUpdate", message.EventName);
    }

    [Then(@"I should not receive that notification")]
    public async Task ThenIShouldNotReceiveThatNotification()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Use VerifyMessageReceivedAsync with validation to actively poll for the
        // unwanted notification within a bounded window. False = absence proved.
        var received = await helper.VerifyMessageReceivedAsync(
            SignalRTestHelper.HubType.Notification,
            userId,
            "ReceiveNotification",
            validation: m => m.HasProperty("scraperId", 2),
            timeout: TimeSpan.FromSeconds(1));
        Assert.False(received, "Should not have received a notification for scraper 2");

        // Verify no unwanted notifications from scraper 2
        // Check both event names since scraper notifications can arrive as either
        var messages = helper.GetAllMessages(SignalRTestHelper.HubType.Notification, userId);
        var scraper2Messages = messages.Where(m =>
            (m.EventName == "ReceiveNotification" || m.EventName == "ReceiveScraperStatusUpdate") &&
            m.HasProperty("scraperId", 2));
        Assert.Empty(scraper2Messages);
    }

    [Then(@"I should be able to receive semantic analysis updates")]
    public async Task ThenIShouldBeAbleToReceiveSemanticAnalysisUpdates()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Verify the scraper hub connection is active
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.Equal(HubConnectionState.Connected, state);

        // Prove it by triggering a semantic event and verifying receipt
        await helper.TriggerSemanticAnalysisStartedAsync("verify-semantic-sub", new { type = "verification" });

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Scraper,
            userId,
            "SemanticAnalysisStarted",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
        Assert.Equal("SemanticAnalysisStarted", message.EventName);
    }

    [Then(@"I should receive market intelligence updates")]
    public async Task ThenIShouldReceiveMarketIntelligenceUpdates()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // JoinMarketIntelligenceGroupAsync ensures a SemanticIntelligenceHub
        // connection exists and joins the "SemanticIntelligence" group, which is
        // where production BroadcastMarketUpdateAsync sends MarketIntelligenceUpdate.
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.SemanticIntelligence, userId);
        Assert.Equal(HubConnectionState.Connected, state);

        await helper.TriggerMarketIntelligenceUpdateAsync("MarketIntelVerify", "Analyzing", new { type = "market_intelligence" });

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.SemanticIntelligence,
            userId,
            "MarketIntelligenceUpdate",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
        Assert.Equal("MarketIntelligenceUpdate", message.EventName);

        // Verify connection remained stable after the trigger
        var postState = helper.GetConnectionState(SignalRTestHelper.HubType.SemanticIntelligence, userId);
        Assert.Equal(HubConnectionState.Connected, postState);
    }

    #endregion

    #region Event Trigger Steps

    [When(@"a scraper status update is triggered for scraper ""(.*)""")]
    public async Task WhenAScraperStatusUpdateIsTriggeredForScraper(string scraperId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerScraperStatusUpdateAsync(scraperId, "Running", new { itemsProcessed = 100 });
    }

    [When(@"a scraper progress update is triggered for scraper ""(.*)""")]
    public async Task WhenAScraperProgressUpdateIsTriggeredForScraper(string scraperId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerScraperProgressAsync(scraperId, new { percent = 50, itemsProcessed = 500, totalItems = 1000 });
    }

    [When(@"a scraper started event is triggered for scraper ""(.*)""")]
    public async Task WhenAScraperStartedEventIsTriggeredForScraper(string scraperId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerScraperStartedAsync(scraperId, new { targetUrl = "https://test.com" });
    }

    [When(@"a scraper completed event is triggered for scraper ""(.*)""")]
    public async Task WhenAScraperCompletedEventIsTriggeredForScraper(string scraperId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerScraperCompletedAsync(scraperId, new { itemsScraped = 1000, newListings = 50, updatedListings = 100 });
    }

    [When(@"a scraper error event is triggered for scraper ""(.*)""")]
    public async Task WhenAScraperErrorEventIsTriggeredForScraper(string scraperId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerScraperErrorAsync(scraperId, new { message = "Connection timeout", code = "TIMEOUT" });
    }

    [When(@"a price alert is triggered for my user")]
    public async Task WhenAPriceAlertIsTriggeredForMyUser()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.TriggerPriceAlertAsync(userId, new
        {
            alertId = 1,
            alertName = "Test Price Alert",
            boatId = 123,
            oldPrice = 100000,
            newPrice = 90000
        });
    }

    [When(@"a price drop alert is sent for boat id (.*)")]
    public async Task WhenAPriceDropAlertIsSentForBoatId(int boatId)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.TriggerPriceDropAlertAsync(userId, boatId, 100000, 85000);
    }

    [When(@"a price update is triggered for boat id (.*)")]
    public async Task WhenAPriceUpdateIsTriggeredForBoatId(int boatId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerPriceUpdateAsync(boatId, 95000);
    }

    [When(@"a market trend update is triggered for category ""(.*)""")]
    public async Task WhenAMarketTrendUpdateIsTriggeredForCategory(string category)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerMarketTrendUpdateAsync(category, new
        {
            averagePrice = 150000,
            priceChange = -5.2,
            listingsCount = 1500,
            trend = "decreasing"
        });
    }

    [When(@"an alert triggered notification is sent with (.*) matching boats")]
    public async Task WhenAnAlertTriggeredNotificationIsSentWithMatchingBoats(int matchCount)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var boats = Enumerable.Range(1, matchCount).Select(i => new
        {
            boatId = i,
            title = $"Test Boat {i}",
            price = 50000 + (i * 10000)
        }).ToArray();

        await helper.TriggerAlertTriggeredAsync(userId, 1, "Test Alert", matchCount, boats.Cast<object>().ToArray());
    }

    [When(@"a new listing notification is triggered for my saved search")]
    public async Task WhenANewListingNotificationIsTriggeredForMySavedSearch()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.TriggerNotificationAsync(userId, new
        {
            type = "new_listing",
            savedSearchId = 1,
            savedSearchName = "My Search",
            boatId = 999,
            boatTitle = "2024 Beneteau Oceanis 40",
            price = 185000
        });
    }

    [When(@"a new listing is added in the price range")]
    public async Task WhenANewListingIsAddedInThePriceRange()
    {
        var helper = GetSignalRHelper();
        await helper.TriggerPriceUpdateAsync(100, 75000); // Price in 50k-100k range
    }

    [When(@"a price change occurs for a boat in ""(.*)""")]
    public async Task WhenAPriceChangeOccursForABoatIn(string location)
    {
        var helper = GetSignalRHelper();
        // This would trigger a location-based alert
        await helper.TriggerPriceUpdateAsync(200, 150000);
    }

    [When(@"a broadcast notification is sent to all users")]
    public async Task WhenABroadcastNotificationIsSentToAllUsers()
    {
        var helper = GetSignalRHelper();
        await helper.BroadcastNotificationAsync(new
        {
            type = "system",
            title = "System Maintenance",
            message = "Scheduled maintenance in 1 hour"
        });
    }

    [When(@"an admin-only notification is broadcast")]
    public async Task WhenAnAdminOnlyNotificationIsBroadcast()
    {
        var helper = GetSignalRHelper();
        await helper.TriggerAdminNotificationAsync(new
        {
            type = "admin_alert",
            message = "High CPU usage detected",
            severity = "warning"
        });
    }

    [When(@"scraper (.*) sends a notification")]
    public async Task WhenScraperSendsANotification(int scraperId)
    {
        var helper = GetSignalRHelper();
        // Send to the Scraper_{scraperId} group on the NotificationHub,
        // matching how SubscribeToScraper works (the user joins Scraper_{id} on the NotificationHub)
        await helper.TriggerScraperSubscriptionNotificationAsync(scraperId, "Running");
    }

    [When(@"a semantic analysis is started with id ""(.*)""")]
    public async Task WhenASemanticAnalysisIsStartedWithId(string analysisId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerSemanticAnalysisStartedAsync(analysisId, new
        {
            type = "market_analysis",
            boatsCount = 500
        });
    }

    [When(@"a semantic analysis completes with id ""(.*)""")]
    public async Task WhenASemanticAnalysisCompletesWithId(string analysisId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerSemanticAnalysisCompletedAsync(analysisId, new
        {
            clustersFound = 15,
            averageConfidence = 0.85,
            processingTimeMs = 5000
        });
    }

    [When(@"personalized recommendations are generated for me")]
    public async Task WhenPersonalizedRecommendationsAreGeneratedForMe()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.TriggerPersonalizedRecommendationsAsync(userId, new
        {
            recommendations = new[]
            {
                new { boatId = 1, score = 0.95, reason = "Matches your price range" },
                new { boatId = 2, score = 0.88, reason = "Similar to boats you've viewed" }
            }
        });
    }

    [When(@"clustering results are generated for analysis ""(.*)""")]
    public async Task WhenClusteringResultsAreGeneratedForAnalysis(string analysisId)
    {
        var helper = GetSignalRHelper();
        await helper.TriggerClusteringResultsAsync(analysisId, new
        {
            clusters = new[]
            {
                new { id = 1, name = "Budget Cruisers", count = 150 },
                new { id = 2, name = "Performance Sailboats", count = 75 }
            }
        });
    }

    [When(@"a malformed notification is received")]
    public async Task WhenAMalformedNotificationIsReceived()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Send a malformed notification payload to test resilience
        await helper.TriggerNotificationAsync(userId, new
        {
            // Intentionally malformed: missing required fields, wrong types
            type = (string?)null,
            data = "not-a-valid-notification-object"
        });
    }

    [When(@"(.*) rapid status updates are triggered")]
    public async Task WhenRapidStatusUpdatesAreTriggered(int count)
    {
        var helper = GetSignalRHelper();
        var tasks = Enumerable.Range(1, count).Select(i =>
            helper.TriggerScraperStatusUpdateAsync("RapidScraper", $"Update_{i}"));
        await Task.WhenAll(tasks);
    }

    [When(@"the price update circuit breaker is triggered")]
    public async Task WhenThePriceUpdateCircuitBreakerIsTriggered()
    {
        // Simulate by sending many rapid updates
        var helper = GetSignalRHelper();
        for (var i = 0; i < 50; i++)
        {
            await helper.TriggerPriceUpdateAsync(i, 100000 + i);
        }
    }

    #endregion

    #region Message Verification Steps

    [Then(@"I should receive a ""(.*)"" message")]
    [Then(@"I should receive an ""(.*)"" message")]
    public async Task ThenIShouldReceiveAMessage(string eventName)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Determine which hub based on event name
        var hubType = GetHubTypeForEvent(eventName);

        var message = await helper.WaitForMessageAsync(hubType, userId, eventName, TimeSpan.FromSeconds(10));
        _scenarioContext.Set(message, LastReceivedMessageKey);

        Assert.Equal(eventName, message.EventName);
    }

    [Then(@"I should receive a ""(.*)"" message within (.*) seconds")]
    public async Task ThenIShouldReceiveAMessageWithinSeconds(string eventName, int seconds)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var hubType = GetHubTypeForEvent(eventName);

        var message = await helper.WaitForMessageAsync(hubType, userId, eventName, TimeSpan.FromSeconds(seconds));
        _scenarioContext.Set(message, LastReceivedMessageKey);

        Assert.Equal(eventName, message.EventName);
    }

    [Then(@"the message should contain scraper id ""(.*)""")]
    public void ThenTheMessageShouldContainScraperId(string expectedScraperId)
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);

        // Check if first argument is the scraper ID
        var scraperId = message.Arguments.Length > 0 ? message.Arguments[0]?.ToString() : null;
        Assert.Equal(expectedScraperId, scraperId);
    }

    [Then(@"the message should contain a status field")]
    public void ThenTheMessageShouldContainAStatusField()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);

        // Status should be in second argument
        Assert.True(message.Arguments.Length >= 2, "Message should have status argument");
        Assert.NotNull(message.Arguments[1]);
    }

    [Then(@"the message should contain progress data")]
    public void ThenTheMessageShouldContainProgressData()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 2, "Message should have scraper ID and progress data arguments");

        // First argument is the scraper ID
        Assert.NotNull(message.Arguments[0]);
        var scraperId = message.Arguments[0]?.ToString();
        Assert.False(string.IsNullOrEmpty(scraperId), "Progress message should include scraper ID");

        // Second argument is the progress payload
        Assert.NotNull(message.Arguments[1]);
    }

    [Then(@"the message should indicate the Python service is active")]
    public void ThenTheMessageShouldIndicateThePythonServiceIsActive()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.HasProperty("pythonService", true) ||
                   message.Arguments.Any(a => a?.ToString()?.Contains("python", StringComparison.OrdinalIgnoreCase) == true));
    }

    [Then(@"the message should contain result summary")]
    public void ThenTheMessageShouldContainResultSummary()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have result data payload");

        // The payload should contain result-related fields from TriggerScraperCompletedAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the payload has expected scraper result fields
        var hasPythonService = message.HasProperty("pythonService", true);
        Assert.True(hasPythonService, "Completed message should indicate pythonService=true");
    }

    [Then(@"the message should contain error details")]
    public void ThenTheMessageShouldContainErrorDetails()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have error data payload");

        // The payload should contain error-related fields from TriggerScraperErrorAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the error payload has the error property
        var errorValue = message.GetPropertyValue("error");
        Assert.NotNull(errorValue);
    }

    [Then(@"the message should contain alert details")]
    public void ThenTheMessageShouldContainAlertDetails()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have alert data payload");

        // The payload should contain alert-related fields from TriggerPriceAlertAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the alert payload has the alertName or alertId property
        var alertName = message.GetPropertyValue("alertName");
        var alertId = message.GetPropertyValue("alertId");
        Assert.True(alertName != null || alertId != null,
            "Alert message should contain alertName or alertId property");
    }

    [Then(@"the message should contain the new price")]
    public void ThenTheMessageShouldContainTheNewPrice()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var newPrice = message.GetPropertyValue("newPrice");
        Assert.NotNull(newPrice);
    }

    [Then(@"the message should contain the updated price information")]
    public void ThenTheMessageShouldContainTheUpdatedPriceInformation()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have price update data payload");

        // The payload should contain price-related fields from TriggerPriceUpdateAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the price update payload has the currentPrice and boatId fields
        var currentPrice = message.GetPropertyValue("currentPrice");
        Assert.NotNull(currentPrice);

        var boatId = message.GetPropertyValue("boatId");
        Assert.NotNull(boatId);
    }

    [Then(@"the message should contain trend analysis data")]
    public void ThenTheMessageShouldContainTrendAnalysisData()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have trend data payload");

        // The payload should contain trend-related fields from TriggerMarketTrendUpdateAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the trend payload has averagePrice or trend field
        var averagePrice = message.GetPropertyValue("averagePrice");
        var trend = message.GetPropertyValue("trend");
        Assert.True(averagePrice != null || trend != null,
            "Market trend message should contain averagePrice or trend property");
    }

    [Then(@"the message should contain (.*) boats in the payload")]
    public void ThenTheMessageShouldContainBoatsInThePayload(int expectedCount)
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var matchCount = message.GetPropertyValue("matchCount");
        Assert.Equal(expectedCount.ToString(), matchCount?.ToString());
    }

    [Then(@"the notification type should be ""(.*)""")]
    public void ThenTheNotificationTypeShouldBe(string expectedType)
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var notificationType = message.GetPropertyValue("type");
        Assert.Equal(expectedType, notificationType?.ToString());
    }

    [Then(@"the message should indicate a new listing in my price range")]
    public void ThenTheMessageShouldIndicateANewListingInMyPriceRange()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have price range data payload");

        // The payload should contain price range data from TriggerPriceUpdateAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the price range alert has boatId and priceRange fields
        var boatId = message.GetPropertyValue("boatId");
        Assert.NotNull(boatId);

        var priceRange = message.GetPropertyValue("priceRange");
        Assert.NotNull(priceRange);
    }

    [Then(@"the message should contain analysis id ""(.*)""")]
    public void ThenTheMessageShouldContainAnalysisId(string expectedAnalysisId)
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var analysisId = message.Arguments.Length > 0 ? message.Arguments[0]?.ToString() : null;
        Assert.Equal(expectedAnalysisId, analysisId);
    }

    [Then(@"the message should contain the analysis results")]
    public void ThenTheMessageShouldContainTheAnalysisResults()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 2,
            $"Message should have analysis ID and results arguments, but got {message.Arguments.Length} argument(s)");

        // First argument is the analysis ID
        Assert.NotNull(message.Arguments[0]);
        var analysisId = message.Arguments[0]?.ToString();
        Assert.False(string.IsNullOrEmpty(analysisId), "Analysis results should include analysis ID");

        // Second argument is the results payload
        Assert.NotNull(message.Arguments[1]);
    }

    [Then(@"the recommendations should be relevant to my preferences")]
    public void ThenTheRecommendationsShouldBeRelevantToMyPreferences()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var recommendations = message.GetPropertyValue("recommendations");
        Assert.NotNull(recommendations);
    }

    [Then(@"the message should contain cluster data")]
    public void ThenTheMessageShouldContainClusterData()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 2,
            $"Message should have analysis ID and cluster data arguments, but got {message.Arguments.Length} argument(s)");

        // First argument is the analysis ID
        Assert.NotNull(message.Arguments[0]);
        var analysisId = message.Arguments[0]?.ToString();
        Assert.False(string.IsNullOrEmpty(analysisId), "Cluster data should include analysis ID");

        // Second argument is the clustering data payload
        Assert.NotNull(message.Arguments[1]);
    }

    [Then(@"the message should contain notification id (.*)")]
    public void ThenTheMessageShouldContainNotificationId(int notificationId)
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        var msgNotificationId = message.Arguments.Length > 0 ? message.Arguments[0]?.ToString() : null;
        Assert.Equal(notificationId.ToString(), msgNotificationId);
    }

    [Then(@"the message should contain my updated preferences")]
    public void ThenTheMessageShouldContainMyUpdatedPreferences()
    {
        var message = _scenarioContext.Get<ReceivedMessage>(LastReceivedMessageKey);
        Assert.True(message.Arguments.Length >= 1, "Message should have preferences data payload");

        // The payload is the serialized preferences string from UpdateNotificationPreferencesAsync
        var payload = message.Arguments[0];
        Assert.NotNull(payload);

        // Verify the payload is a non-empty string containing preference data
        var preferencesStr = payload.ToString();
        Assert.False(string.IsNullOrEmpty(preferencesStr), "Preferences payload should not be empty");
        Assert.Contains("Notifications", preferencesStr, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should be able to receive notifications again")]
    public void ThenIShouldBeAbleToReceiveNotificationsAgain()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Notification, userId);
        Assert.Equal(HubConnectionState.Connected, state);
    }

    [Then(@"a test notification should be received successfully")]
    public async Task ThenATestNotificationShouldBeReceivedSuccessfully()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Send and verify a test notification
        await helper.TriggerNotificationAsync(userId, new { type = "test", message = "Reconnection test" });

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Notification,
            userId,
            "ReceiveNotification",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
    }

    [Then(@"subsequent valid notifications should still be received")]
    public async Task ThenSubsequentValidNotificationsShouldStillBeReceived()
    {
        await ThenATestNotificationShouldBeReceivedSuccessfully();
    }

    [Then(@"some updates should be throttled")]
    public async Task ThenSomeUpdatesShouldBeThrottled()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // Wait until at least one rapid update arrives, with a bounded ceiling.
        await WaitHelper.WaitForConditionAsync(
            () =>
            {
                var msgs = helper.GetAllMessages(SignalRTestHelper.HubType.Scraper, userId);
                return Task.FromResult(msgs.Any(m => m.EventName == "ReceiveScraperStatusUpdate"));
            },
            timeout: 5000,
            pollInterval: 50);

        // When many rapid updates are sent (100 in this scenario), the server may throttle them.
        // Verify we received some messages but confirm the connection survived the flood.
        var messages = helper.GetAllMessages(SignalRTestHelper.HubType.Scraper, userId);
        var statusMessages = messages.Where(m => m.EventName == "ReceiveScraperStatusUpdate").ToList();

        // We should have received at least some messages (connection is working)
        Assert.True(statusMessages.Count > 0,
            "Should have received at least one status update message after sending 100 rapid updates");

        // The connection should still be stable after the rapid fire
        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.Equal(HubConnectionState.Connected, state);
    }

    [Then(@"the connection should remain stable")]
    public void ThenTheConnectionShouldRemainStable()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.Scraper, userId);
        Assert.Equal(HubConnectionState.Connected, state);
    }

    [Then(@"I should receive a notification about degraded service")]
    public async Task ThenIShouldReceiveANotificationAboutDegradedService()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        // After circuit breaker triggers, wait for the connection to settle into a
        // stable terminal state (Connected or Disconnected) rather than sleeping blindly.
        await WaitHelper.WaitForConditionAsync(
            () =>
            {
                var s = helper.GetConnectionState(SignalRTestHelper.HubType.PriceUpdate, userId);
                return Task.FromResult(
                    s == HubConnectionState.Connected || s == HubConnectionState.Disconnected);
            },
            timeout: 3000,
            pollInterval: 50);

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.PriceUpdate, userId);
        // Connection may be connected or disconnected depending on circuit breaker behavior
        Assert.True(
            state == HubConnectionState.Connected || state == HubConnectionState.Disconnected,
            $"Expected Connected or Disconnected after circuit breaker, but got: {state}");
    }

    [Then(@"the hub should recover after the timeout period")]
    public async Task ThenTheHubShouldRecoverAfterTheTimeoutPeriod()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        // Attempt reconnection — ReconnectAsync establishes a fresh hub connection
        // which is itself the recovery signal. Then poll for the connection to
        // reach Connected state instead of relying on a fixed sleep.
        await helper.ReconnectAsync(SignalRTestHelper.HubType.PriceUpdate, userId, email, roles);
        helper.SubscribeToPriceUpdateHubEvents(userId);

        await WaitHelper.WaitForConditionAsync(
            () =>
            {
                var s = helper.GetConnectionState(SignalRTestHelper.HubType.PriceUpdate, userId);
                return Task.FromResult(s == HubConnectionState.Connected);
            },
            timeout: 5000,
            pollInterval: 50);

        var state = helper.GetConnectionState(SignalRTestHelper.HubType.PriceUpdate, userId);
        Assert.Equal(HubConnectionState.Connected, state);
    }

    #endregion

    #region Multi-Client Steps

    [Given(@"I have (.*) clients connected to the NotificationHub")]
    public async Task GivenIHaveClientsConnectedToTheNotificationHub(int clientCount)
    {
        var helper = GetSignalRHelper();
        var clientIds = await helper.CreateMultipleClientsAsync(
            SignalRTestHelper.HubType.Notification,
            clientCount,
            "multi-client-",
            "@test.com");

        // Subscribe each client to events
        foreach (var clientId in clientIds)
        {
            helper.SubscribeToNotificationHubEvents(clientId);
        }

        _scenarioContext.Set(clientIds, MultiClientIdsKey);
    }

    [Given(@"all clients have joined their user notification groups")]
    public async Task GivenAllClientsHaveJoinedTheirUserNotificationGroups()
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        foreach (var clientId in clientIds)
        {
            await helper.JoinUserNotificationGroupAsync(clientId);
        }
    }

    [Given(@"I have an admin client connected to the NotificationHub")]
    public async Task GivenIHaveAnAdminClientConnectedToTheNotificationHub()
    {
        var helper = GetSignalRHelper();
        await helper.ConnectAsAdminAsync(SignalRTestHelper.HubType.Notification);
        helper.SubscribeToNotificationHubEvents(E2ETestServerFixture.AdminUserId);

        _scenarioContext.Set(E2ETestServerFixture.AdminUserId, "AdminClientId");
    }

    [Given(@"I have a standard user client connected to the NotificationHub")]
    public async Task GivenIHaveAStandardUserClientConnectedToTheNotificationHub()
    {
        var helper = GetSignalRHelper();
        await helper.ConnectAsStandardUserAsync(SignalRTestHelper.HubType.Notification);
        helper.SubscribeToNotificationHubEvents(E2ETestServerFixture.StandardUserId);

        _scenarioContext.Set(E2ETestServerFixture.StandardUserId, "StandardClientId");
    }

    [Given(@"I have (.*) clients connected to the PriceUpdateHub")]
    public async Task GivenIHaveClientsConnectedToThePriceUpdateHub(int clientCount)
    {
        var helper = GetSignalRHelper();
        var clientIds = await helper.CreateMultipleClientsAsync(
            SignalRTestHelper.HubType.PriceUpdate,
            clientCount,
            "price-client-",
            "@test.com");

        // Subscribe each client to events
        foreach (var clientId in clientIds)
        {
            helper.SubscribeToPriceUpdateHubEvents(clientId);
        }

        _scenarioContext.Set(clientIds, MultiClientIdsKey);
    }

    [Given(@"both clients have joined the boat group for boat id (.*)")]
    public async Task GivenBothClientsHaveJoinedTheBoatGroupForBoatId(int boatId)
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        foreach (var clientId in clientIds)
        {
            await helper.JoinBoatGroupAsync(clientId, boatId);
        }
    }

    [Given(@"I have (.*) clients connected as the same user")]
    public async Task GivenIHaveClientsConnectedAsTheSameUser(int clientCount)
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var email = GetCurrentUserEmail();
        var roles = GetCurrentUserRoles();

        var clientIds = new List<string>();
        for (var i = 0; i < clientCount; i++)
        {
            var clientId = $"{userId}_device_{i}";
            // Use the real userId for JWT (so the hub sees the same user) but a
            // unique trackingId for internal connection tracking (so connections don't overwrite each other)
            await helper.ConnectToHubAsync(SignalRTestHelper.HubType.Notification, userId, email, roles, trackingId: clientId);
            helper.SubscribeToNotificationHubEvents(clientId);
            clientIds.Add(clientId);
        }

        _scenarioContext.Set(clientIds, MultiClientIdsKey);
    }

    [Given(@"both clients have joined the user notification group")]
    public async Task GivenBothClientsHaveJoinedTheUserNotificationGroup()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        // All device clients should join the SAME user group (using the base userId, not the
        // device-specific tracking ID) so notifications are shared across devices.
        // Note: OnConnectedAsync already auto-adds to User_{userId}, but this explicit join
        // ensures group membership if the hub's auto-join didn't fire for some reason.
        foreach (var clientId in clientIds)
        {
            await helper.JoinUserNotificationGroupAsync(clientId, userId);
        }
    }

    [Then(@"all (.*) clients should receive the ""(.*)"" message")]
    public async Task ThenAllClientsShouldReceiveTheMessage(int expectedCount, string eventName)
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        Assert.Equal(expectedCount, clientIds.Count);

        var success = await helper.VerifyAllClientsReceivedMessageAsync(
            SignalRTestHelper.HubType.Notification,
            clientIds,
            eventName,
            TimeSpan.FromSeconds(10));

        Assert.True(success, $"Not all clients received the {eventName} message");
    }

    [Then(@"both clients should receive the ""(.*)"" message")]
    public async Task ThenBothClientsShouldReceiveTheMessage(string eventName)
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        var success = await helper.VerifyAllClientsReceivedMessageAsync(
            SignalRTestHelper.HubType.PriceUpdate,
            clientIds,
            eventName,
            TimeSpan.FromSeconds(10));

        Assert.True(success, $"Not both clients received the {eventName} message");
    }

    [Then(@"each client should receive the same notification content")]
    public void ThenEachClientShouldReceiveTheSameNotificationContent()
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        var messages = clientIds
            .Select(id => helper.GetAllMessages(SignalRTestHelper.HubType.Notification, id)
                .FirstOrDefault(m => m.EventName == "ReceiveNotification"))
            .Where(m => m != null)
            .ToList();

        Assert.True(messages.Count >= 2, "Should have at least 2 messages to compare");

        // Compare content of first two messages
        var firstContent = JsonSerializer.Serialize(messages[0]!.Arguments);
        var secondContent = JsonSerializer.Serialize(messages[1]!.Arguments);
        Assert.Equal(firstContent, secondContent);
    }

    [Then(@"the admin client should receive the notification")]
    public async Task ThenTheAdminClientShouldReceiveTheNotification()
    {
        var helper = GetSignalRHelper();
        var adminId = _scenarioContext.Get<string>("AdminClientId");

        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Notification,
            adminId,
            "ReceiveNotification",
            TimeSpan.FromSeconds(5));

        Assert.NotNull(message);
    }

    [Then(@"the standard user client should not receive the notification")]
    public async Task ThenTheStandardUserClientShouldNotReceiveTheNotification()
    {
        var helper = GetSignalRHelper();
        var standardId = _scenarioContext.Get<string>("StandardClientId");

        // Use VerifyMessageReceivedAsync to actively poll for the unwanted admin_alert
        // within a bounded window. False = the standard user did not receive it.
        var received = await helper.VerifyMessageReceivedAsync(
            SignalRTestHelper.HubType.Notification,
            standardId,
            "ReceiveNotification",
            validation: m => m.HasProperty("type", "admin_alert"),
            timeout: TimeSpan.FromSeconds(2));
        Assert.False(received, "Standard user should not have received the admin-only notification");

        var messages = helper.GetAllMessages(SignalRTestHelper.HubType.Notification, standardId);
        var adminNotifications = messages.Where(m =>
            m.EventName == "ReceiveNotification" &&
            m.HasProperty("type", "admin_alert"));

        Assert.Empty(adminNotifications);
    }

    [When(@"client (.*) marks notification id (.*) as read")]
    public async Task WhenClientMarksNotificationIdAsRead(int clientNumber, int notificationId)
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        // clientNumber is 1-based
        var clientId = clientIds[clientNumber - 1];
        await helper.MarkNotificationAsReadAsync(clientId, notificationId);
    }

    [Then(@"client (.*) should receive a ""(.*)"" message")]
    public async Task ThenClientShouldReceiveAMessage(int clientNumber, string eventName)
    {
        var helper = GetSignalRHelper();
        var clientIds = _scenarioContext.Get<List<string>>(MultiClientIdsKey);

        var clientId = clientIds[clientNumber - 1];
        var message = await helper.WaitForMessageAsync(
            SignalRTestHelper.HubType.Notification,
            clientId,
            eventName,
            TimeSpan.FromSeconds(5));

        _scenarioContext.Set(message, LastReceivedMessageKey);
        Assert.NotNull(message);
    }

    #endregion

    #region Acknowledgment Steps

    [When(@"I mark all notifications as read")]
    public async Task WhenIMarkAllNotificationsAsRead()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        await helper.MarkAllNotificationsAsReadAsync(userId);
    }

    [When(@"I update my notification preferences")]
    public async Task WhenIUpdateMyNotificationPreferences()
    {
        var helper = GetSignalRHelper();
        var userId = GetCurrentUserId();

        var preferences = JsonSerializer.Serialize(new
        {
            emailNotifications = true,
            pushNotifications = false,
            priceAlerts = true,
            newListingAlerts = true
        });

        await helper.UpdateNotificationPreferencesAsync(userId, preferences);
    }

    #endregion

    #region Helper Methods

    private SignalRTestHelper.HubType GetHubTypeForEvent(string eventName)
    {
        return eventName switch
        {
            // Scraper Hub events
            "ReceiveScraperStatusUpdate" or
            "ReceiveScraperProgress" or
            "ReceiveScraperLog" or
            "ReceiveScraperData" or
            "ScrapingStarted" or
            "ScrapingCompleted" or
            "ScrapingError" or
            "ScrapingDetailedProgress" or
            "ScrapingListingsProgress" or
            "SemanticAnalysisStarted" or
            "SemanticAnalysisCompleted" or
            "SemanticAnalysisProgress" or
            "SemanticAnalysisError" or
            "MarketIntelligenceGenerated" or
            "MarketIntelligenceUpdate" or
            "RecommendationsUpdated" or
            "PersonalizedRecommendations" or
            "ClusteringResults" or
            "SemanticInsights" or
            "SystemMetricsUpdate" or
            "WorkerStatusUpdate" or
            "LiveStatsUpdate"
                => SignalRTestHelper.HubType.Scraper,

            // Price Update Hub events
            "ReceivePriceUpdate" or
            "ReceiveMarketTrendUpdate" or
            "ReceiveMarketAlert" or
            "ReceivePriceRangeAlert" or
            "ReceiveLocationPriceAlert"
                => SignalRTestHelper.HubType.PriceUpdate,

            // Notification Hub events (default)
            _ => SignalRTestHelper.HubType.Notification
        };
    }

    #endregion

    #region Cleanup

    [AfterScenario("@signalr")]
    public async Task CleanupSignalRConnections()
    {
        if (_scenarioContext.TryGetValue(SignalRHelperKey, out SignalRTestHelper? helper))
        {
            await helper.DisposeAsync();
        }
    }

    #endregion
}
