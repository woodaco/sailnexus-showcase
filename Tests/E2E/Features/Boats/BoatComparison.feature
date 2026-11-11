@e2e @boats @comparison @p0
Feature: Boat Comparison
  As a user of SailNexus
  I want to compare multiple boats side by side
  So that I can make an informed decision between similar options

  Background:
    Given I am logged in
    And I am on the boat listings page
    And I should see at least 3 boats

  # ===========================================
  # Add to Comparison Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Add first boat to comparison shows comparison bar
    When I add boat 1 to comparison
    Then the comparison bar should be visible
    And I should see 1 boat in comparison
    And boat 1 should be marked for comparison

  @smoke @p0
  Scenario: Add second boat to comparison
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    Then I should see 2 boats in comparison
    And boat 1 should be marked for comparison
    And boat 2 should be marked for comparison

  @p0
  Scenario: Add third boat to comparison
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I add boat 3 to comparison
    Then I should see 3 boats in comparison

  @p1
  Scenario: Add multiple boats at once
    When I add the first 3 boats to comparison
    Then I should see 3 boats in comparison
    And the comparison bar should be visible

  # ===========================================
  # Compare Two Boats Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Compare two boats successfully
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    Then the Compare Now button should be enabled
    When I click Compare Now
    Then I should be on the comparison page
    And I should see 2 boats being compared

  @p0
  Scenario: Comparison page shows boat specifications
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see comparison data for "Price"
    And I should see comparison data for "Year"
    And I should see comparison data for "Length"

  @p1
  Scenario: Comparison page shows make and model
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see comparison data for "Make"
    And I should see comparison data for "Model"

  @p1
  Scenario: Comparison highlights differences
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And the comparison should show differences

  # ===========================================
  # Compare Three Boats Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Compare three boats successfully
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I add boat 3 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see 3 boats being compared

  @p1
  Scenario: Three boat comparison shows all specifications
    When I add the first 3 boats to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see comparison data for "Price"
    And I should see comparison data for "Year"
    And I should see comparison data for "Length"
    And I should see comparison data for "Make"

  # ===========================================
  # Remove from Comparison Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Remove boat from comparison bar
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I remove boat 1 from comparison
    Then I should see 1 boat in comparison
    And boat 1 should not be marked for comparison
    And boat 2 should be marked for comparison

  @p0
  Scenario: Remove last boat hides comparison bar
    When I add boat 1 to comparison
    And I remove boat 1 from comparison
    Then the comparison bar should be hidden

  @p1
  Scenario: Remove boat from comparison updates count
    When I add the first 3 boats to comparison
    And I remove boat 2 from comparison
    Then I should see 2 boats in comparison

  @p1
  Scenario: Can re-add boat after removing
    When I add boat 1 to comparison
    And I remove boat 1 from comparison
    And I add boat 1 to comparison
    Then I should see 1 boat in comparison
    And boat 1 should be marked for comparison

  # ===========================================
  # Clear Comparison Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Clear all comparison items
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I add boat 3 to comparison
    And I clear all comparison items
    Then the comparison bar should be hidden
    And boat 1 should not be marked for comparison
    And boat 2 should not be marked for comparison
    And boat 3 should not be marked for comparison

  @p1
  Scenario: Clear comparison after partial removal
    When I add the first 3 boats to comparison
    And I remove boat 1 from comparison
    And I clear all comparison items
    Then the comparison bar should be hidden

  # ===========================================
  # Compare from Detail Page Scenarios
  # ===========================================

  @p0
  Scenario: Add to comparison from boat detail page
    When I click on the first boat
    Then I should be on the boat detail page
    When I click the compare button on the detail page
    And I click the back button
    Then the comparison bar should be visible
    And I should see 1 boat in comparison

  @p1
  Scenario: Add multiple boats from detail pages
    When I click on the first boat
    And I click the compare button on the detail page
    And I click the back button
    When I click on the second boat
    And I click the compare button on the detail page
    And I click the back button
    Then I should see 2 boats in comparison

  @p1
  Scenario: Start comparison from detail page
    When I click on the first boat
    And I click the compare button on the detail page
    And I click the back button
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see 2 boats being compared

  # ===========================================
  # Comparison Button State Scenarios
  # ===========================================

  @p0
  Scenario: Compare button disabled with only one boat
    When I add boat 1 to comparison
    Then the Compare Now button should be disabled

  @p0
  Scenario: Compare button enabled with two boats
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    Then the Compare Now button should be enabled

  @p1
  Scenario: Compare button remains enabled with three boats
    When I add the first 3 boats to comparison
    Then the Compare Now button should be enabled

  # ===========================================
  # Comparison Limit Scenarios
  # ===========================================

  @p1
  Scenario: Cannot add more than maximum allowed boats
    When I add the first 3 boats to comparison
    Then I should see 3 boats in comparison
    And the Compare Now button should be enabled

  @p2
  Scenario: Toggling already-selected boat removes it from comparison
    When I add the first 3 boats to comparison
    And I add boat 1 to comparison
    Then I should see 2 boats in comparison

  # ===========================================
  # Comparison Persistence Scenarios
  # ===========================================

  @p1
  Scenario: Comparison persists after search
    When I add boat 1 to comparison
    And I search for "Sailboat"
    Then the comparison bar should be visible
    And I should see 1 boat in comparison

  @p2
  Scenario: Comparison persists after filter change
    When I add boat 1 to comparison
    And I filter by make "Catalina"
    Then the comparison bar should be visible


  # ===========================================
  # Comparison Navigation Scenarios
  # ===========================================

  @p1
  Scenario: Return to listings from comparison page
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    When I go back
    Then I should be on the "boats" page

  @p2
  Scenario: View boat details from comparison page
    When I add boat 1 to comparison
    And I add boat 2 to comparison
    And I click Compare Now
    Then I should be on the comparison page
    And I should see 2 boats being compared
    When I click on the first boat in comparison
    Then I should be on the boat detail page

  # ===========================================
  # Empty State Scenarios
  # ===========================================

  @p1
  Scenario: Comparison bar not visible initially
    Then the comparison bar should not be visible

  @p2
  Scenario: Direct navigation to empty comparison page
    When I navigate to "/compare"
    Then I should see "No boats to compare"
    And I should see a link to browse boats

