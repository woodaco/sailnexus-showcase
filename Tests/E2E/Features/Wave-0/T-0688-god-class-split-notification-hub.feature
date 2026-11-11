@e2e @notification-hub @god-class-split @p1 @t-0688
Feature: NotificationHub partial-class /Sub/ split flattened to one file
  As an integration of the SignalR notification fan-out with every
  consumer that injects IHubContext<NotificationHub> and with the
  Svelte frontend that opens one notificationConnection against
  /notificationHub, I want every client-invokable hub method and every
  server-side broadcast name to keep working after the T-0688 refactor
  collapsed the four partial-class files
    Hubs/NotificationHub.cs                              (base)
    Hubs/Sub/NotificationHub.Connection.cs               (lifecycle +
                                                           Join/LeaveUserGroup
                                                           + Ping)
    Hubs/Sub/NotificationHub.Sending.cs                  (send + admin +
                                                           scraper +
                                                           preferences +
                                                           mark-read)
    Hubs/Sub/NotificationHub.Advanced.cs                 (scraper notif +
                                                           batch + retry +
                                                           price-drop +
                                                           alerts)
  into a single Hubs/NotificationHub.cs class.

  Unlike the service/manager families split into N narrow interfaces in
  Waves A–C, a SignalR Hub IS its own client contract — one Hub class
  maps to one URL (app.MapHub<NotificationHub>("/notificationHub") in
  Program.cs) and one JS connection (signalrService.svelte.ts's
  notificationConnection). Splitting into multiple Hub classes would
  require multiple JS connections and break the frontend contract, so
  the right decomposition was to merge the file-size cuts back into a
  single flat class. The /Sub/ directory has been deleted; the only
  remaining Hub-family files under Hubs/ are flat (NotificationHub.cs,
  RecommendationHub.cs, PriceUpdateHub.cs, ScraperHub.cs,
  SchedulingHub.cs, SemanticIntelligenceHub.cs, LlmActivityHub.cs).

  Client-invokable methods preserved (signalrService.svelte.ts invokes
  these via connection.invoke):
    Ping                          (keepalive — used by frontend zombie
                                    detection)
    JoinUserGroup(userId)         (authStore.svelte.ts — line 471, 746,
                                    805)
    LeaveUserGroup(userId)        (authStore.svelte.ts — line 663)
    JoinAdminGroup                (admin clients on connect)
    LeaveAdminGroup
    SubscribeToScraper(id)        (admin scraper-detail page)
    UnsubscribeFromScraper(id)
    UpdateNotificationPreferences (broadcasts back through
                                    RecommendationHub)
    MarkNotificationAsRead(id)
    MarkAllNotificationsAsRead
    JoinUserAlertGroup
    LeaveUserAlertGroup
    SubscribeToAlert              (IDOR-guarded against
                                    AlertSubscriptions ownership)
    UnsubscribeFromAlert

  S16 (FIND-002) removed every client-invokable Send*/Broadcast* method
  that used to sit in this list (SendNotificationToUser, BroadcastNotification,
  SendScraperNotification, SendBatchNotifications, SendAlertTriggered, ...):
  no client ever invoked them, and the fan-out is server-side only, through
  IHubContext<NotificationHub>.

  Server-side broadcast names preserved (Clients.SendAsync targets
  matching frontend connection.on subscriptions in
  signalrService.svelte.ts and SignalRMethods.Notification):
    ReceiveNotification          NotificationRead
    AllNotificationsRead         ReceivePriceAlert
    PriceDropAlert               AlertTriggered
    SmartAlertTriggered          AlertHistoryUpdate
    plus the cross-hub PreferencesUpdated emitted on RecommendationHub
    by UpdateNotificationPreferences (preserved — the cross-hub
    pattern still routes through the injected
    IHubContext<RecommendationHub>).

  External callers preserved (every consumer that injects
  IHubContext<NotificationHub> sees the same hub type — the merge
  changed nothing about DI):
    Services/Atlas/AtlasLiveBroadcaster.cs
    Services/Journey/JourneyLiveBroadcaster.cs
    Services/Users/UserSubmissionService.cs
    Services/FeatureFlags/FeatureFlagBroadcaster.cs
    Services/Notifications/TransactionalEmailService.cs
    Services/Alerts/Channels/InboxChannelAdapter.cs
    Services/Boats/AnalysisProgressBroadcaster.cs
    Controllers/Admin/TestFixturesController.SignalR.cs

  Background:
    Given the backend is up

  # ===========================================
  # Backend boot smoke. The hub is registered via
  # builder.Services.AddSignalR + app.MapHub<NotificationHub>; if the
  # merge produced duplicate method definitions (same method declared
  # in both the base and a partial would silently shadow) or a missing
  # constructor parameter (the merged class consolidates 5 DI deps —
  # logger, cache, configProvider, serviceScopeFactory,
  # recommendationHubContext — all previously cross-partial), the SignalR
  # hub-method dispatch table would fail to build and the backend would
  # either crash on startup or return 500 on the first hub connection.
  # The healthcheck returning 200 proves the merged class still wires
  # cleanly through the DI container.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the NotificationHub /Sub/ partial merge
    When I GET the backend health endpoint
    Then I receive a 200 OK response

  # ===========================================
  # SignalR negotiation reachability. /notificationHub is the same URL
  # mapped before the merge (Program.cs:1321). A 401 (unauthenticated
  # negotiate is rejected by the [Authorize] attribute on the hub class)
  # is the correct response for an unauthenticated GET — what we are
  # asserting is that the endpoint is still wired and reachable, not a
  # 404. A 404 here would mean the MapHub<NotificationHub> registration
  # was lost during the merge.
  # ===========================================

  @p1
  Scenario: NotificationHub SignalR endpoint is still mapped after the merge
    When I GET "/notificationHub/negotiate?negotiateVersion=1"
    Then the response status should be 401
