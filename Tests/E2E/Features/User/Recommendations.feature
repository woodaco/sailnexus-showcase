@e2e @user @recommendations @ai @p1 @flaky
Feature: AI Recommendations
  As a pro user of SailNexus
  I want to receive personalized boat recommendations
  So that I can discover boats that match my preferences and browsing history

  Background:
    Given I am logged in as a pro user
    And I am on the recommendations page

  @smoke @p0
  Scenario: Display recommendations page
    Then I should see the recommendations page
    And I should see recommendation cards

  @p0
  Scenario: Recommendation cards show match scores
    Then the recommendation cards should display match score information

  @p0
  Scenario: Personalization score visible
    Then I should see the personalization score card

  @p1
  Scenario: Navigate to market insights tab
    When I click the market insights tab
    Then the market insights content should be displayed

  @p1
  Scenario: Navigate to market context tab
    When I click the market context tab
    Then the market context content should be displayed

  @p1
  Scenario: Grid view mode
    When I click the grid view button
    Then the recommendations should be displayed in grid layout

  @p1
  Scenario: List view mode
    When I click the list view button
    Then the recommendations should be displayed in list layout

  @p1
  Scenario: Refresh recommendations
    When I click the refresh recommendations button
    Then the recommendations should reload

  @p1
  Scenario: Summary statistics display
    Then I should see the recommendations count card
    And I should see the average score card
    And I should see the average price card

  @p2
  Scenario: Empty state when no recommendations
    Given the recommendations API returns an empty response
    When I refresh the page
    Then I should see the recommendations empty state

  @p2
  Scenario: Error state handling
    Given the recommendations API returns an error
    When I refresh the page
    Then I should see the recommendations error state
