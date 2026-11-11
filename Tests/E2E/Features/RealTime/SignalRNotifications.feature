@e2e @signalr @realtime @p1
Feature: SignalR Real-Time Notifications
  As a SailNexus user
  I want to receive real-time updates via SignalR
  So that I can stay informed about scraper status, price changes, and new listings

  Background:
    Given I am authenticated as a standard user
    And the SignalR hubs are available

  # =============================================================================
  # Scraper Status Updates
  # =============================================================================

  @p1 @scraper
  Scenario: Receive scraper status update
    Given I am connected to the ScraperHub
    And I have joined the monitoring group
    When a scraper status update is triggered for scraper "YachtWorld"
    Then I should receive a "ReceiveScraperStatusUpdate" message
    And the message should contain scraper id "YachtWorld"
    And the message should contain a status field

  @p1 @scraper
  Scenario: Receive scraper progress update
    Given I am connected to the ScraperHub
    And I have joined the monitoring group
    When a scraper progress update is triggered for scraper "BoatTrader"
    Then I should receive a "ReceiveScraperProgress" message within 10 seconds
    And the message should contain progress data

  @p2 @scraper
  Scenario: Receive scraper started notification
    Given I am connected to the ScraperHub
    When a scraper started event is triggered for scraper "SailboatListings"
    Then I should receive a "ScrapingStarted" message
    And the message should indicate the Python service is active

  @p2 @scraper
  Scenario: Receive scraper completed notification
    Given I am connected to the ScraperHub
    When a scraper completed event is triggered for scraper "YachtWorld"
    Then I should receive a "ScrapingCompleted" message
    And the message should contain result summary

  @p2 @scraper
  Scenario: Receive scraper error notification
    Given I am connected to the ScraperHub
    When a scraper error event is triggered for scraper "BoatTrader"
    Then I should receive a "ScrapingError" message
    And the message should contain error details

  # =============================================================================
  # Price Alert Notifications
  # =============================================================================

  @p0 @smoke @price
  Scenario: Receive price alert notification
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When a price alert is triggered for my user
    Then I should receive a "ReceivePriceAlert" message
    And the message should contain alert details

  @p1 @price
  Scenario: Receive price drop alert for watched boat
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When a price drop alert is sent for boat id 123
    Then I should receive a "PriceDropAlert" message
    And the message should contain the new price

  @p1 @price
  Scenario: Receive price update for specific boat
    Given I am connected to the PriceUpdateHub
    And I have joined the boat group for boat id 1
    When a price update is triggered for boat id 1
    Then I should receive a "ReceivePriceUpdate" message
    And the message should contain the updated price information

  @p2 @price
  Scenario: Receive market trend update for category
    Given I am connected to the PriceUpdateHub
    And I have joined the market category group "sailboat"
    When a market trend update is triggered for category "sailboat"
    Then I should receive a "ReceiveMarketTrendUpdate" message
    And the message should contain trend analysis data

  @p2 @price
  Scenario: Receive alert triggered notification with matching boats
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When an alert triggered notification is sent with 5 matching boats
    Then I should receive an "AlertTriggered" message
    And the message should contain 5 boats in the payload

  # =============================================================================
  # New Listing Notifications
  # =============================================================================

  @p1 @listings
  Scenario: Receive new listing notification
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When a new listing notification is triggered for my saved search
    Then I should receive a "ReceiveNotification" message
    And the notification type should be "new_listing"

  @p1 @listings
  Scenario: Receive notification for listings in price range
    Given I am connected to the PriceUpdateHub
    And I have joined the price range group for 50000 to 100000
    When a new listing is added in the price range
    Then I should receive a "ReceivePriceRangeAlert" message
    And the message should indicate a new listing in my price range

  @p2 @listings
  Scenario: Receive location-based price alert
    Given I am connected to the PriceUpdateHub
    And I have joined the location price group "San Diego, CA"
    When a price change occurs for a boat in "San Diego, CA"
    Then I should receive a "ReceiveLocationPriceAlert" message

  # =============================================================================
  # Multiple Clients
  # =============================================================================

  @p1 @multiclient
  Scenario: Multiple clients receive updates simultaneously
    Given I have 3 clients connected to the NotificationHub
    And all clients have joined their user notification groups
    When a broadcast notification is sent to all users
    Then all 3 clients should receive the "ReceiveNotification" message
    And each client should receive the same notification content

  @p2 @multiclient
  Scenario: Admin and standard users receive appropriate notifications
    Given I have an admin client connected to the NotificationHub
    And I have a standard user client connected to the NotificationHub
    And the admin has joined the admin notification group
    When an admin-only notification is broadcast
    Then the admin client should receive the notification
    And the standard user client should not receive the notification

  @p2 @multiclient
  Scenario: Multiple clients watching same boat receive price updates
    Given I have 2 clients connected to the PriceUpdateHub
    And both clients have joined the boat group for boat id 42
    When a price update is triggered for boat id 42
    Then both clients should receive the "ReceivePriceUpdate" message

  # =============================================================================
  # Connection Management and Reconnection
  # =============================================================================

  @p1 @connection
  Scenario: Reconnection after disconnect
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When my connection is interrupted
    And I reconnect to the NotificationHub
    And I rejoin my user notification group
    Then I should be able to receive notifications again
    And a test notification should be received successfully

  @p2 @connection
  Scenario: Automatic reconnection attempt on network failure
    Given I am connected to the ScraperHub
    When the connection times out
    Then the client should attempt to reconnect
    And the reconnection should succeed within 30 seconds

  @p2 @connection
  Scenario: Connection state is maintained correctly
    Given I am connected to the NotificationHub
    Then the connection state should be "Connected"
    When I disconnect from the hub
    Then the connection state should be "Disconnected"

  @p3 @connection
  Scenario: Handle server-side connection abort gracefully
    Given I am connected to the NotificationHub
    When the server aborts my connection
    Then I should receive a disconnection event
    And the client should not crash

  # =============================================================================
  # Notification Acknowledgment
  # =============================================================================

  @p1 @acknowledgment
  Scenario: Notification acknowledgment updates other clients
    Given I have 2 clients connected as the same user
    And both clients have joined the user notification group
    When client 1 marks notification id 456 as read
    Then client 2 should receive a "NotificationRead" message
    And the message should contain notification id 456

  @p1 @acknowledgment
  Scenario: Mark all notifications as read
    Given I am connected to the NotificationHub
    And I have joined my user notification group
    When I mark all notifications as read
    Then I should receive an "AllNotificationsRead" message

  @p2 @acknowledgment
  Scenario: Notification preferences update is confirmed
    Given I am connected to the NotificationHub
    When I update my notification preferences
    Then I should receive a "PreferencesUpdated" message
    And the message should contain my updated preferences

  # =============================================================================
  # Group Management
  # =============================================================================

  @p2 @groups
  Scenario: Join and leave scraper monitoring group
    Given I am connected to the ScraperHub
    When I join the monitoring group
    Then I should be subscribed to scraper status updates
    When I leave the monitoring group
    Then I should no longer receive scraper status updates

  @p2 @groups
  Scenario: Subscribe to specific scraper notifications
    Given I am authenticated as an admin user
    And I am connected to the NotificationHub
    When I subscribe to scraper id 1
    Then I should receive notifications for scraper 1 only
    When scraper 2 sends a notification
    Then I should not receive that notification

  @p2 @groups
  Scenario: Join semantic monitoring group
    Given I am connected to the ScraperHub
    When I join the semantic monitoring group
    Then I should be able to receive semantic analysis updates

  @p3 @groups
  Scenario: Join market intelligence group
    Given I am connected to the ScraperHub
    When I join the market intelligence group
    Then I should receive market intelligence updates

  # =============================================================================
  # Semantic Intelligence Updates
  # =============================================================================

  @p2 @semantic
  Scenario: Receive semantic analysis started notification
    Given I am connected to the ScraperHub
    And I have joined the semantic monitoring group
    When a semantic analysis is started with id "analysis-001"
    Then I should receive a "SemanticAnalysisStarted" message
    And the message should contain analysis id "analysis-001"

  @p2 @semantic
  Scenario: Receive semantic analysis completed notification
    Given I am connected to the ScraperHub
    And I have joined the semantic monitoring group
    When a semantic analysis completes with id "analysis-002"
    Then I should receive a "SemanticAnalysisCompleted" message
    And the message should contain the analysis results

  @p3 @semantic
  Scenario: Receive personalized recommendations
    Given I am connected to the ScraperHub
    And I am authenticated with my user id
    When personalized recommendations are generated for me
    Then I should receive a "PersonalizedRecommendations" message
    And the recommendations should be relevant to my preferences

  @p3 @semantic
  Scenario: Receive clustering results notification
    Given I am connected to the ScraperHub
    When clustering results are generated for analysis "cluster-001"
    Then I should receive a "ClusteringResults" message
    And the message should contain cluster data

  # =============================================================================
  # Error Handling and Edge Cases
  # =============================================================================

  @p2 @errors
  Scenario: Handle malformed message gracefully
    Given I am connected to the NotificationHub
    When a malformed notification is received
    Then the client should not crash
    And subsequent valid notifications should still be received

  @p3 @errors
  Scenario: Rate limiting prevents excessive messages
    Given I am connected to the ScraperHub as an admin
    When 100 rapid status updates are triggered
    Then some updates should be throttled
    And the connection should remain stable

  @p3 @errors
  Scenario: Circuit breaker prevents hub overload
    Given I am connected to the PriceUpdateHub
    When the price update circuit breaker is triggered
    Then I should receive a notification about degraded service
    And the hub should recover after the timeout period
