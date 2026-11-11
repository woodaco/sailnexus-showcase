@e2e @user @analytics @p2
Feature: User Analytics
  As a pro user of SailNexus
  I want to view my analytics dashboard
  So that I can track my activity and market engagement

  Background:
    Given I am logged in as a pro user
    And I am on the analytics page

  @smoke @p0
  Scenario: Display analytics page
    Then the analytics page should be visible

  @p0
  Scenario: Timeframe selector visible
    Then the timeframe selector should be visible

  @p1
  Scenario: KPI cards render
    Then the KPI cards container should be visible

  @p1
  Scenario: Auto-refresh toggle works
    When I click the auto-refresh toggle
    Then the auto-refresh toggle should be toggled

  @p1
  Scenario: Manual refresh works
    When I click the analytics refresh button
    Then the analytics data should be refreshed
