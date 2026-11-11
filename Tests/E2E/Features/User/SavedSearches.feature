@e2e @user @saved-searches @p0
Feature: Saved Searches
  As a registered user of SailNexus
  I want to save and manage my search criteria
  So that I can quickly run frequent searches and get notified of new matches

  Background:
    Given I am logged in

  @smoke @p0
  Scenario: Save current search from boat listings
    Given I am on the boat listings page
    And I filter by make "Catalina"
    And I filter by price range $50,000 to $100,000
    When I click Save Search
    And I enter search name "My Catalina Search"
    And I confirm save search
    Then I should see a success notification
    And I should have a saved search named "My Catalina Search"

  @smoke @p0
  Scenario: View saved searches list
    Given I have saved searches
    When I navigate to the saved searches page
    Then I should see a list of my saved searches
    And each search should show its name
    And each search should show its criteria summary

  @p0
  Scenario: Run a saved search
    Given I have a saved search named "Budget Boats"
    When I navigate to the saved searches page
    And I click Run on the "Budget Boats" search
    Then I should be on the "boats" page
    And the filters should match the saved criteria

  @p0 @reset
  Scenario: Delete a saved search
    Given I have a saved search named "Old Search"
    When I navigate to the saved searches page
    And I click Delete on the "Old Search" search
    And I confirm the deletion
    Then I should see a success notification
    And the search "Old Search" should no longer appear

  @p1
  Scenario: Edit saved search name
    Given I have a saved search named "Original Name"
    When I navigate to the saved searches page
    And I click Edit on the "Original Name" search
    And I change the name to "Updated Name"
    And I save the changes
    Then I should see a success notification
    And I should see the search named "Updated Name"

  @p1
  Scenario: Edit saved search criteria
    Given I have a saved search named "My Search"
    When I navigate to the saved searches page
    And I click Edit on the "My Search" search
    And I modify the price range to $30,000 to $80,000
    And I save the changes
    Then I should see a success notification
    And the search criteria should be updated

  @p1
  Scenario: Enable notifications for saved search
    Given I have a saved search named "Watch List"
    When I navigate to the saved searches page
    And I toggle notifications on for "Watch List"
    Then I should see a confirmation message
    And notifications should be enabled for "Watch List"

  @p1
  Scenario: Disable notifications for saved search
    Given I have a saved search named "Watch List" with notifications enabled
    When I navigate to the saved searches page
    And I toggle notifications off for "Watch List"
    Then I should see a confirmation message
    And notifications should be disabled for "Watch List"

  @p1
  Scenario: View search results count for saved search
    Given I have a saved search named "Popular Boats"
    When I navigate to the saved searches page
    Then I should see the current matching count for "Popular Boats"

  @p1
  Scenario: View new matches since last run
    Given I have a saved search named "My Boats"
    And there are 5 new boats matching this search since last run
    When I navigate to the saved searches page
    Then I should see "5 new" indicator on "My Boats"

  @p1
  Scenario: Save search with all filter types
    Given I am on the boat listings page
    And I apply comprehensive filters:
      | Make     | Min Price | Max Price | Min Year | Max Year | Min Length | Max Length | Hull Material |
      | Beneteau | $75,000   | $200,000  | 2015     | 2023     | 35ft       | 45ft       | Fiberglass    |
    When I click Save Search
    And I enter search name "Premium Cruisers"
    And I confirm save search
    Then I should see a success notification
    And the saved search should include all filter criteria

  @p2
  Scenario: Duplicate saved search
    Given I have a saved search named "Base Search"
    When I navigate to the saved searches page
    And I click Duplicate on the "Base Search" search
    And I enter name "Base Search Copy"
    And I confirm duplication
    Then I should have saved searches named "Base Search" and "Base Search Copy"

  @p2
  Scenario: Sort saved searches by last run date
    Given I have multiple saved searches
    When I navigate to the saved searches page
    And I sort by "Last Run"
    Then the searches should be ordered by last run date

  @p2
  Scenario: Filter saved searches by notification status
    Given I have saved searches with mixed notification settings
    When I navigate to the saved searches page
    And I filter by "With Notifications"
    Then I should only see searches with notifications enabled

  @p2
  Scenario: Saved search share link
    Given I have a saved search named "Great Finds"
    When I navigate to the saved searches page
    And I click Share on the "Great Finds" search
    Then I should see a shareable URL
    And the URL should load the search criteria when visited

  @p2 @reset
  Scenario: Maximum saved searches limit
    Given I have reached the maximum saved searches limit
    When I try to save a new search
    Then I should see a limit reached message
    And I should be prompted to delete existing searches or upgrade

  @p2
  Scenario: Saved search notification frequency settings
    Given I have a saved search named "Daily Watch"
    When I navigate to the saved searches page
    And I click notification settings for "Daily Watch"
    Then I should be able to set notification frequency to "Daily"
    And I should be able to set notification frequency to "Instant"
    And I should be able to set notification frequency to "Weekly"
