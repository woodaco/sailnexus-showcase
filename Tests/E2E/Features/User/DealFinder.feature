@e2e @user @deals @p1
Feature: Deal Finder
  As a registered user of SailNexus
  I want to find the best deals on boats
  So that I can identify underpriced listings and price drops

  Background:
    Given I am logged in
    And I am on the deals page

  @smoke @p0
  Scenario: Display deals page
    Then I should see the deals page
    And I should see the deals grid

  @p0
  Scenario: Show deals stats bar
    Then I should see the deals stats bar
    And the stats bar should show total deals
    And the stats bar should show amazing deals count
    And the stats bar should show price drops count
    And the stats bar should show average score

  @p0
  Scenario: Deal card shows information
    Then the first deal card should show a title
    And the first deal card should show a price
    And the first deal card should show a score badge

  @p1
  Scenario: Deal score badge colors
    Then the deal score badge should be visible
    And the deal score badge should contain a numeric score

  @p1
  Scenario: Toggle filters panel
    When I click the filters toggle
    Then the filters panel should be visible
    When I click the filters toggle
    Then the filters panel should not be visible

  @p1
  Scenario: View deal details navigates
    When I click view details on the first deal
    Then I should be navigated to the boat detail page

  @p1
  Scenario: Add deal to favorites
    When I click add to favorites on the first deal
    Then I should see a success notification

  @p1
  Scenario: Refresh deals
    When I click the refresh deals button
    Then the deals grid should reload

  # @destructive: 'Given the deals API returns an empty response' resets
  # the DB to BasicUsersOnly (zero boats). Without a post-scenario reseed,
  # every subsequent scenario in the feature fails because there are no
  # deals to render.
  @p2 @destructive
  Scenario: Empty state when no deals
    Given the deals API returns an empty response
    When I refresh the page
    Then I should see the deals empty state

  @p2 @reset
  Scenario: AI insight on deal card
    Then I should see an AI insight section on a deal card
