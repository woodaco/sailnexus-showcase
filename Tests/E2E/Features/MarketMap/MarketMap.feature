# Segments come from E2EClusterSeeder (Default + AdminAnalytics seeds); the
# clustering job itself (Python + Qdrant + LLM) never runs in the E2E stack.
@e2e @user @market-map @p1
Feature: Market Map
  As a sailboat buyer
  I want to see the market in segments and find boats that fit my favorites
  So that I can spot deals and understand where my favorites sit in the market

  Background:
    Given I am logged in as a user with an active AI subscription
    And the database has seed listings clustered into segments

  @smoke @p1
  Scenario: User lands on Market Map and sees the headline scatter
    When I navigate to "/app/market-map"
    Then the page should load with HTTP 200
    And the heading "Market Map" should be visible
    And the headline scatter chart should be visible
    And the segment chips bar should list at least 2 segments
    And there should be no console errors

  @p1
  Scenario: Removed /app/semantic-clustering route returns 404
    When I navigate to "/app/semantic-clustering"
    Then the page should load with HTTP 404

  @p1
  Scenario: Favorites populate the Your Match rail
    Given I have favorited 3 boats spanning 2 segments
    When I navigate to "/app/market-map"
    Then the Your Match rail should list exactly 2 favorite segments
    And each rail entry should show its favorite count

  @p1
  Scenario: Fewer than 3 favorites shows the prompt CTA
    Given I have favorited 1 boat
    When I navigate to "/app/market-map"
    Then the Your Match rail should display "Favorite a few boats"

  @p1
  Scenario: Clicking a segment chip opens segment detail
    When I navigate to "/app/market-map"
    And I click the first segment chip
    Then the URL should contain "?segment="
    And the price distribution chart should be visible
    And the year distribution chart should be visible
    And the length distribution chart should be visible
    And the segment Leaflet map should be visible

  @p1
  Scenario: Boat lookup highlights the boat in the scatter
    When I navigate to "/app/market-map"
    And I enter a valid boat URL into the lookup box
    And I submit the lookup form
    Then the URL should contain "?boat="
    And the nearest-neighbors list should show ranked boats

  @p1 @sparse-catalog
  Scenario: Empty state when too few listings
    Given the database has fewer than 50 active boat listings
    When I navigate to "/app/market-map"
    Then the empty-state copy "indexing new boats daily" should be visible
    And the "Browse all listings" CTA should be visible

  @p1 @admin
  Scenario: Admin can trigger recluster with a chosen algorithm
    Given I am logged in as an admin
    When I navigate to "/app/market-map"
    And I open the clustering-controls drawer
    And I select "DBSCAN" as the algorithm
    And I click "Re-cluster now"
    Then a SemanticConfigChangeAudit row should be created with ChangeType="Recluster"
    # The cluster rows are written by the Python clustering worker, which the
    # E2E stack does not run; the request it is enqueued with is what we own.
    And the recluster request should carry the algorithm "dbscan"

  @p2 @realtime
  Scenario: Live progress updates while a recluster runs
    When I navigate to "/app/market-map"
    And the clustering worker reports recluster progress
    Then the status line should display "Refreshing market segments"
    When the AnalysisCompleted SignalR event fires
    Then a toast notification "Market map updated" should appear

  @p1 @boat-detail
  Scenario: Boat detail page links into the Market Map
    Given a clustered boat with ID 1
    When I navigate to "/app/boats/1"
    Then the "Show in Market Map" button should be visible
    And clicking it should route to "/app/market-map?boat=1"
