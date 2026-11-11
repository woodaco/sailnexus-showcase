@e2e @boats @favorites @p0
Feature: User Favorites
  As a user of SailNexus
  I want to manage my favorite boats
  So that I can easily track and compare boats I am interested in

  Background:
    Given I am logged in as "e2e-user@test.com"
    And I have no favorite boats
    And I am on the boat listings page
    And there are boats available

  # ============================================================================
  # Add to Favorites from Listing
  # ============================================================================

  @smoke @p0
  Scenario: Add boat to favorites from listing page
    When I click the favorite button on boat 1
    Then boat 1 should be marked as favorite
    And I should see a success toast "Added to Favorites"

  @p0
  Scenario: Favorite button shows filled state after adding
    When I click the favorite button on boat 1
    Then the favorite button on boat 1 should be filled
    And the favorite count in header should increase by 1

  @p1
  Scenario: Add multiple boats to favorites from listing
    When I click the favorite button on boat 1
    And I click the favorite button on boat 2
    And I click the favorite button on boat 3
    Then boat 1 should be marked as favorite
    And boat 2 should be marked as favorite
    And boat 3 should be marked as favorite
    And I should have 3 boats in my favorites

  # ============================================================================
  # Add to Favorites from Detail Page
  # ============================================================================

  @smoke @p0
  Scenario: Add boat to favorites from detail page
    When I view boat 1 details
    And I click the favorite button on the detail page
    Then the boat should be marked as favorite on the detail page
    And I should see a success toast "Added to Favorites"

  @p1
  Scenario: Favorite state persists when navigating back to listings
    When I view boat 1 details
    And I click the favorite button on the detail page
    And I navigate back to the boat listings page
    Then boat 1 should be marked as favorite

  @p1
  Scenario: Favorite state reflects correctly when returning to detail page
    When I click the favorite button on boat 1
    And I view boat 1 details
    Then the boat should be marked as favorite on the detail page

  # ============================================================================
  # Remove from Favorites
  # ============================================================================

  @smoke @p0
  Scenario: Remove boat from favorites via listing page
    Given boat 1 is in my favorites
    When I click the favorite button on boat 1
    Then boat 1 should not be marked as favorite
    And I should see a toast "Removed from Favorites"

  @p0 @flaky
  Scenario: Remove boat from favorites via detail page
    Given boat 1 is in my favorites
    When I view boat 1 details
    And I click the favorite button on the detail page
    Then the boat should not be marked as favorite on the detail page
    And I should see a toast "Removed from Favorites"

  @p1
  Scenario: Remove boat from favorites page
    Given boat 1 is in my favorites
    And I am on the favorites page
    When I click the remove button on favorite boat 1
    Then the boat should be removed from my favorites list
    And I should see a toast "Removed from Favorites"

  @p1
  Scenario: Remove boat shows confirmation when configured
    Given boat 1 is in my favorites
    And I am on the favorites page
    And confirmation dialogs are enabled
    When I click the remove button on favorite boat 1
    Then I should see a confirmation dialog "Remove from favorites?"
    When I confirm the removal
    Then the boat should be removed from my favorites list

  # ============================================================================
  # View Favorites List
  # ============================================================================

  @smoke @p0
  Scenario: View favorites page shows all favorited boats
    Given I have favorited the following boats:
      | Boat Index |
      | 1          |
      | 2          |
      | 3          |
    When I navigate to the favorites page
    Then I should see 3 boats in my favorites list
    And the favorites page should display boat cards

  @p0 @reset
  Scenario: Favorites page shows empty state when no favorites
    Given I have no favorite boats
    When I navigate to the favorites page
    Then I should see the empty favorites message
    And I should see a link to browse boats

  @p1
  Scenario: Click on favorite boat navigates to detail page
    Given boat 1 is in my favorites
    And I am on the favorites page
    When I click on the favorite boat 1 card
    Then I should be on the boat detail page
    And I should see the boat details

  @p1
  Scenario: Favorites page displays boat information correctly
    Given boat 1 is in my favorites
    And I am on the favorites page
    Then I should see the boat title
    And I should see the boat price
    And I should see the boat make and model
    And I should see the boat image

  @p2
  Scenario: Favorites page shows date added
    Given boat 1 is in my favorites
    And I am on the favorites page
    Then I should see the date the boat was favorited

  # ============================================================================
  # Sort Favorites
  # ============================================================================

  @p1 @reset
  Scenario: Sort favorites by date added (newest first)
    Given I have multiple favorites added at different times
    And I am on the favorites page
    When I sort favorites by "Date Added (Newest)"
    Then the favorites should be sorted by date descending

  @p1 @reset
  Scenario: Sort favorites by date added (oldest first)
    Given I have multiple favorites added at different times
    And I am on the favorites page
    When I sort favorites by "Date Added (Oldest)"
    Then the favorites should be sorted by date ascending

  @p1 @reset
  Scenario: Sort favorites by price (low to high)
    Given I have multiple favorites with different prices
    And I am on the favorites page
    When I sort favorites by "Price (Low to High)"
    Then the favorites should be sorted by price ascending

  @p1 @reset
  Scenario: Sort favorites by price (high to low)
    Given I have multiple favorites with different prices
    And I am on the favorites page
    When I sort favorites by "Price (High to Low)"
    Then the favorites should be sorted by price descending

  @p1 @reset
  Scenario: Sort favorites by boat name
    Given I have multiple favorites
    And I am on the favorites page
    When I sort favorites by "Name (A-Z)"
    Then the favorites should be sorted alphabetically

  @p2
  Scenario: Sort preference persists across page reload
    Given I have multiple favorites
    And I am on the favorites page
    When I sort favorites by "Price (Low to High)"
    And I refresh the page
    Then the sort option should still be "Price (Low to High)"
    And the favorites should be sorted by price ascending

  # ============================================================================
  # Clear All Favorites
  # ============================================================================

  @p1 @reset
  Scenario: Clear all favorites button removes all favorites
    Given I have favorited the following boats:
      | Boat Index |
      | 1          |
      | 2          |
      | 3          |
    And I am on the favorites page
    When I click Clear all favorites
    And I confirm the clear action
    Then I should have 0 boats in my favorites
    And I should see the empty favorites message

  @p1
  Scenario: Clear all favorites shows confirmation dialog
    Given I have multiple favorites
    And I am on the favorites page
    When I click Clear all favorites
    Then I should see a confirmation dialog "Clear all favorites?"
    And the confirmation should warn about removing all boats

  @p1
  Scenario: Cancel clear all favorites keeps favorites intact
    Given I have 3 favorites
    And I am on the favorites page
    When I click Clear all favorites
    And I cancel the clear action
    Then I should still have 3 boats in my favorites

  @p2 @reset
  Scenario: Clear all button is hidden when no favorites
    Given I have no favorite boats
    When I navigate to the favorites page
    Then the Clear all button should not be visible

  # ============================================================================
  # Favorites Limit Handling
  # ============================================================================

  @p1 @favorites-limit-50 @flaky
  Scenario: Notify user when approaching favorites limit
    Given I have 45 favorites out of 50 allowed
    When I click the favorite button on boat 1
    Then boat 1 should be marked as favorite
    And I should see a warning "You are approaching your favorites limit"

  @p1 @favorites-limit-50
  Scenario: Prevent adding favorites when at limit
    Given I have reached the favorites limit of 50
    When I click the favorite button on a new boat
    Then the boat should not be added to favorites
    And I should see an error "Favorites limit reached. Remove some favorites to add more."

  @p2 @favorites-limit-50
  Scenario: Show favorites count in header with limit indicator
    Given I have 25 favorites out of 50 allowed
    Then the favorites counter should show "25/50"

  @p2 @favorites-limit-50
  Scenario: Favorites limit indicator changes color near limit
    Given I have 48 favorites out of 50 allowed
    Then the favorites counter should show warning styling

  # ============================================================================
  # Favorites Sync Across Sessions
  # ============================================================================

  @p1
  Scenario: Favorites persist after logout and login
    Given I have favorited boat 1
    When I log out
    And I log in as "e2e-user@test.com"
    And I navigate to the favorites page
    Then I should see boat 1 in my favorites list

  @p1 @wip
  Scenario: Favorites sync across browser tabs
    Given I have the favorites page open
    When I open the boat listings in a new tab
    And I click the favorite button on boat 1 in the new tab
    And I switch to the original favorites tab
    And I refresh the page
    Then I should see boat 1 in my favorites list

  @p2 @wip
  Scenario: Favorites update in real-time via SignalR
    Given I have the favorites page open
    When I open the boat listings in a new tab
    And I click the favorite button on boat 1 in the new tab
    And I switch to the original favorites tab
    Then I should see boat 1 appear in my favorites list without refreshing

  @p2 @wip
  Scenario: Unfavoriting in one tab reflects in another
    Given I have boat 1 in my favorites
    And I have the favorites page open
    When I open the boat listings in a new tab
    And I click the favorite button on boat 1 to remove it in the new tab
    And I switch to the original favorites tab
    Then boat 1 should be removed from the favorites list without refreshing

  # ============================================================================
  # Favorites Integration with Other Features
  # ============================================================================

  @p2
  Scenario: Compare selected favorites
    Given I have favorited the following boats:
      | Boat Index |
      | 1          |
      | 2          |
    And I am on the favorites page
    When I select boat 1 for comparison
    And I select boat 2 for comparison
    And I click Compare selected
    Then I should be on the comparison page
    And I should see 2 boats being compared

  @p2 @wip
  Scenario: Quick view favorite boat
    Given boat 1 is in my favorites
    And I am on the favorites page
    When I click quick view on favorite boat 1
    Then I should see the quick view modal
    And I should see the boat details in the modal

  @p2
  Scenario: Favorite boat from search results
    When I search for "Catalina"
    And I click the favorite button on the first result
    Then the first result should be marked as favorite
    And I should have 1 boat in my favorites

  @p2
  Scenario: Unfavorite from comparison page
    Given I have favorited boat 1
    And boat 1 is being compared
    When I click the favorite button on the comparison page
    Then boat 1 should not be marked as favorite on the comparison page
    And I should have 0 boats in my favorites
