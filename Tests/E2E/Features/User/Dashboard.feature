@e2e @user @dashboard @p0
Feature: User Dashboard
  As a registered user of SailNexus
  I want to view my personalized dashboard
  So that I can quickly access my saved items and see relevant information

  Background:
    Given I am logged in
    And I am on the dashboard

  @smoke @p0
  Scenario: Dashboard displays welcome message with user name
    Then I should see a welcome message
    And the welcome message should contain my name

  @smoke @p0
  Scenario: Dashboard displays all main widgets
    Then I should see the favorites widget
    And I should see the saved searches widget
    And I should see the price alerts widget
    And I should see the recently viewed widget

  @p0
  Scenario: Dashboard shows correct favorites count
    Given I have 3 boats in my favorites
    When I refresh the page
    Then the favorites count should be 3

  @p0
  Scenario: Dashboard shows correct saved searches count
    Given I have 2 saved searches
    When I refresh the page
    Then the saved searches count should be 2

  @p0
  Scenario: Dashboard shows correct active alerts count
    Given I have 5 active price alerts
    When I refresh the page
    Then the active alerts count should be 5

  @p1
  Scenario: User can view recent activity on dashboard
    Given I have viewed some boats recently
    When I refresh the page
    Then I should see recent activity items
    And the activity items should show timestamps

  @p1
  Scenario: User can navigate to favorites from dashboard widget
    When I click View All Favorites on the dashboard
    Then I should be on the "favorites" page

  @p1
  Scenario: User can navigate to saved searches from dashboard widget
    When I click View All Searches on the dashboard
    Then I should be on the "saved-searches" page

  @p1
  Scenario: User can navigate to price alerts from dashboard widget
    When I click View All Alerts on the dashboard
    Then I should be on the "price-alerts" page

  @p1
  Scenario: Quick action to browse boats works
    When I click the Browse Boats quick action
    Then I should be on the "boats" page

  @p1
  Scenario: Quick action to create alert works
    When I click the Create Alert quick action
    Then I should see the create alert dialog

  @p1
  Scenario: Quick action to search boats works
    When I click the Search Boats quick action
    Then I should be on the "boats" page
    And the search box should be focused

  @p1
  Scenario: Dashboard recommendations widget shows personalized boats
    Given I have preferences for sailboats
    When I refresh the page
    Then I should see recommended boats
    And the recommendations should match my preferences

  @p2
  Scenario: Dashboard updates in real-time when price changes
    Given I have a boat in my favorites
    When the boat's price changes
    Then I should see a price change notification on the dashboard

  @p2
  Scenario: Empty dashboard state for new users
    Given I am a new user with no activity
    When I am on the dashboard
    Then I should see getting started suggestions
    And I should see a prompt to browse boats

  @p2
  Scenario: Dashboard loads widgets asynchronously
    When I am on the dashboard
    Then the dashboard should show loading indicators initially
    And widgets should load progressively

  @p2
  Scenario: Dashboard remembers user's widget layout preferences
    When I collapse the favorites widget
    And I refresh the page
    Then the favorites widget should be collapsed

  @p2
  Scenario: Mobile responsive dashboard layout
    Given I am on a mobile device
    When I am on the dashboard
    Then widgets should stack vertically
    And all widgets should be accessible
