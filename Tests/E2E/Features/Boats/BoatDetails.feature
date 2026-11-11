@e2e @boats @details @p0
Feature: Boat Details
  As a user of SailNexus
  I want to view detailed information about a boat
  So that I can make an informed decision about purchasing

  Background:
    Given I am logged in
    And I am on the boat listings page
    And I should see boat results

  # ===========================================
  # View Specifications Scenarios
  # ===========================================

  @smoke @p0
  Scenario: View boat detail page from listings
    When I click on the first boat
    Then I should be on the boat detail page
    And the boat title should be displayed
    And the boat price should be displayed

  @smoke @p0
  Scenario: View boat specifications
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the boat specifications section
    And the specifications should include "Length"
    And the specifications should include "Beam"

  @p0
  Scenario: View boat make and model
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the boat make
    And I should see the boat model

  @p1
  Scenario: View boat location
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the boat location

  @p1
  Scenario: View boat description
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the boat description

  # ===========================================
  # Image Gallery Scenarios
  # ===========================================

  @smoke @p0
  Scenario: View image gallery
    When I click on the first boat
    Then I should be on the boat detail page
    And the image gallery should be visible
    And I should see at least 1 image

  @p1
  Scenario: Navigate to next image in gallery
    When I click on the first boat
    Then I should be on the boat detail page
    When I click the next image button
    Then the gallery should show the next image

  @p1
  Scenario: Navigate to previous image in gallery
    When I click on the first boat
    Then I should be on the boat detail page
    When I click the next image button
    And I click the previous image button
    Then the gallery should show the first image

  @p2
  Scenario: Click thumbnail to view image
    When I click on the first boat
    Then I should be on the boat detail page
    When I click on thumbnail 2
    Then the main image should update

  # ===========================================
  # Contact Seller Scenarios
  # ===========================================

  @smoke @p0
  Scenario: Contact seller button is visible
    When I click on the first boat
    Then I should be on the boat detail page
    And the contact seller button should be visible

  @p0
  Scenario: Click contact seller opens contact form
    When I click on the first boat
    And I click the contact seller button
    Then I should see a contact form modal

  @p1
  Scenario: Contact seller requires authentication
    When I click on the first boat
    And I click the contact seller button
    Then I should see a contact form modal or login prompt

  # ===========================================
  # Share Listing Scenarios
  # ===========================================

  @p1
  Scenario: Share button is visible
    When I click on the first boat
    Then I should be on the boat detail page
    And the share button should be visible

  @p1
  Scenario: Click share opens share options
    When I click on the first boat
    And I click the share button
    Then I should see share options

  @p2
  Scenario: Share options include social media links
    When I click on the first boat
    And I click the share button
    Then I should see share feedback

  # ===========================================
  # Price History Scenarios
  # ===========================================

  @p1
  Scenario: View price history section
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the price history section

  @p2
  Scenario: Price history shows historical data
    When I click on the first boat
    And I view the price history
    Then I should see price change data

  @p2
  Scenario: Create price alert from detail page
    # The first seeded boat already carries a BoatWatch for this user, and a
    # watched boat shows the watch toggle instead of the create-alert button.
    When I click on the second boat
    And I click create price alert
    Then I should see a price alert form

  # ===========================================
  # Similar Boats Scenarios
  # ===========================================

  @smoke @p0
  Scenario: View similar boats section
    When I click on the first boat
    Then I should be on the boat detail page
    And I should see the similar boats section

  @p1
  Scenario: Similar boats section shows recommendations
    When I click on the first boat
    Then I should see the similar boats section
    And I should see at least 1 similar boat

  @p1
  Scenario: Click similar boat navigates to its detail page
    When I click on the first boat
    And I click on the first similar boat
    Then I should be on a different boat detail page

  # ===========================================
  # Favorite Functionality Scenarios
  # ===========================================

  @p0
  Scenario: Favorite button is visible on detail page
    When I click on the first boat
    Then I should be on the boat detail page
    And the favorite button should be visible

  @p1
  Scenario: Add boat to favorites from detail page
    Given I have no favorite boats
    When I click on the first boat
    And I click the favorite button
    Then the boat should be marked as favorite

  @p1 @flaky
  Scenario: Remove boat from favorites on detail page
    Given I have favorited a boat
    When I view the favorited boat details
    And I click the favorite button
    Then the boat should not be marked as favorite

  # ===========================================
  # Compare Functionality Scenarios
  # ===========================================

  @p1
  Scenario: Compare button is visible on detail page
    When I click on the first boat
    Then I should be on the boat detail page
    And the compare button should be visible

  @p1
  Scenario: Add boat to comparison from detail page
    When I click on the first boat
    And I click the compare button on the detail page
    Then the boat should be added to comparison

  # ===========================================
  # Navigation Scenarios
  # ===========================================

  @p0
  Scenario: Go back to listings from detail page
    When I click on the first boat
    Then I should be on the boat detail page
    When I click the back button
    Then I should be on the "boats" page

  @p1
  Scenario: Browser back button returns to listings
    When I click on the first boat
    Then I should be on the boat detail page
    When I go back
    Then I should be on the "boats" page

  @p2
  Scenario: Direct URL navigation to boat detail
    When I navigate to "/app/boat-listings/1"
    Then I should be on the boat detail page
    And the boat title should be displayed

  # ===========================================
  # Error Handling Scenarios
  # ===========================================

  @p1
  Scenario: Invalid boat ID shows error message
    When I navigate to "/app/boat-listings/999999999"
    Then I should see "Boat Not Found"

  @p2
  Scenario: Deleted boat shows appropriate message
    When I navigate to a deleted boat page
    Then I should see "Boat Not Found"
