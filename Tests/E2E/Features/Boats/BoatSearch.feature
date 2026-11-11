@e2e @boats @search @p0
Feature: Boat Search
  As a user of SailNexus
  I want to search and filter boat listings
  So that I can find boats that match my criteria

  Background:
    Given I am logged in
    And I am on the boat listings page

  # ===========================================
  # Basic Search Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Search for boats by keyword
    When I search for "Catalina"
    Then I should see boat results
    And I should see boats matching "Catalina"

  @smoke @p0
  Scenario: Search for boats by pressing Enter
    When I search by pressing Enter for "Beneteau"
    Then I should see boat results
    And I should see boats matching "Beneteau"

  @p0
  Scenario: Search returns no results for non-existent boat
    When I search for "XyzNonExistentBoatMake123"
    Then I should see no results

  # ===========================================
  # Price Filter Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Filter boats by price range
    When I filter by price range $50,000 to $100,000
    Then I should see boat results
    And all boats should be priced between $50,000 and $100,000
    And I should see active filters

  @p1
  Scenario: Filter boats by minimum price only
    When I filter by minimum price $75,000
    Then I should see boat results
    And I should see active filters

  @p1
  Scenario: Filter boats by maximum price only
    When I filter by maximum price $50,000
    Then I should see boat results
    And I should see active filters

  # ===========================================
  # Make/Model Filter Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Filter boats by make
    When I filter by make "Jeanneau"
    Then I should see boat results
    And all boats should have make "Jeanneau"
    And I should see active filters

  @p1
  Scenario: Filter boats by hull material
    When I filter by hull material "Fiberglass"
    Then I should see boat results
    And I should see active filters

  @p1
  Scenario: Filter boats by rig type
    When I filter by rig type "Sloop"
    Then I should see boat results
    And I should see active filters

  # ===========================================
  # Year Filter Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Filter boats by year range
    When I filter by year range 2015 to 2023
    Then I should see boat results
    And I should see active filters

  @p1
  Scenario: Filter boats by recent years only
    When I filter by year range 2020 to 2025
    Then I should see boat results
    And all boats should have year between 2020 and 2025

  # ===========================================
  # Length Filter Scenarios
  # ===========================================

  @p1
  Scenario: Filter boats by length range
    When I filter by length range 30ft to 40ft
    Then I should see boat results
    And I should see active filters

  @p1
  Scenario: Filter boats by larger size range
    When I filter by length range 45ft to 60ft
    Then I should see boat results
    And I should see active filters

  # ===========================================
  # Combined Filter Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Apply multiple filters using table
    When I apply filters:
      | Make     | Min Price | Max Price | Min Year | Max Year |
      | Beneteau | $50,000   | $400,000  | 2010     | 2023     |
    Then I should see boat results
    And I should see active filters

  @p0
  Scenario: Search with text and price filter combined
    When I search for "Hunter"
    And I filter by price range $25,000 to $200,000
    Then I should see boat results
    And I should see active filters

  @p1
  Scenario: Apply multiple individual filters sequentially
    When I filter by make "Hunter"
    And I filter by year range 2010 to 2020
    And I filter by price range $30,000 to $200,000
    Then I should see boat results
    And I should see active filters

  # ===========================================
  # Sort Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Sort results by price low to high
    And I sort by "Price: Low to High"
    Then I should see boat results
    And the results should be sorted by price ascending

  @p0
  Scenario: Sort results by price high to low
    And I sort by "Price: High to Low"
    Then I should see boat results
    And the results should be sorted by price descending

  @p1
  Scenario: Sort results by newest first
    And I sort by "Year: Newest First"
    Then I should see boat results
    And the results should be sorted by year newest first

  @p1
  Scenario: Sort results by oldest first
    And I sort by "Year: Oldest First"
    Then I should see boat results
    And the results should be sorted by year oldest first

  @p2
  Scenario: Sort results by length
    And I sort by "Length: Longest First"
    Then I should see boat results
    And the results should be sorted by length descending

  # ===========================================
  # Clear Filters Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Clear all filters returns full results
    When I filter by make "Catalina"
    And I filter by price range $50,000 to $100,000
    Then I should see active filters
    When I clear all filters
    Then I should see boat results

  @p1
  Scenario: Clear filters after search restores all listings
    When I search for "Beneteau"
    And I filter by year range 2015 to 2020
    And I clear all filters
    Then I should see boat results

  # ===========================================
  # No Results Handling Scenarios
  # ===========================================

  @p0
  Scenario: No results when filters are too restrictive
    When I apply filters:
      | Make     | Min Price   | Max Price   | Min Year | Max Year |
      | Catalina | $10,000,000 | $20,000,000 | 2025     | 2030     |
    Then I should see no results

  @p1
  Scenario: No results message is clear and helpful
    When I search for "CompletelyFakeBoatThatDoesNotExist999"
    Then I should see no results
    And I should see "No Boats Found"

  # ===========================================
  # View Toggle Scenarios
  # ===========================================

  @p1
  Scenario: Switch to grid view
    When I switch to grid view
    Then I should see boat results
    And the grid view should be active

  @p1
  Scenario: Switch to list view
    When I switch to list view
    Then I should see boat results
    And the list view should be active

  @p2
  Scenario: View preference persists after search
    When I switch to grid view
    And I search for "Catalina"
    Then I should see boat results
    And the grid view should be active

  # ===========================================
  # Pagination Scenarios
  # ===========================================

  @p1
  Scenario: Pagination is available for large result sets
    Given additional search testing data is seeded
    And I am on the boat listings page
    Then I should see boat results
    And pagination should be available

  @p1
  Scenario: Navigate to next page of results
    Given additional search testing data is seeded
    And I am on the boat listings page
    Then I should see boat results
    When I go to the next page
    Then I should see boat results

  @p2
  Scenario: Navigate to previous page after going to next
    Given additional search testing data is seeded
    And I am on the boat listings page
    When I go to the next page
    And I go to the previous page
    Then I should see boat results

  # ===========================================
  # Results Count Scenarios
  # ===========================================

  @p1
  Scenario: Results count is displayed
    Then I should see boat results
    And the results count should show "Listings Found"

  @p2
  Scenario: Results count updates when filters applied
    When I filter by make "Catalina"
    Then I should see boat results
    And the results count should show "Listings Found"

  # ===========================================
  # URL State Scenarios
  # ===========================================

  @p2
  Scenario: Search query is reflected in URL
    When I search for "Catalina"
    Then the URL should contain "Catalina"

  @p2
  Scenario: Filters are reflected in URL
    When I filter by make "Beneteau"
    Then the URL should contain "make"

  @p2
  Scenario: Refreshing page preserves search state
    When I search for "Hunter"
    And I refresh the page
    Then I should see boats matching "Hunter"
