@e2e @user @market-analysis @p2
Feature: Market Analysis
  As a pro user of SailNexus
  I want to view market analysis data
  So that I can make informed decisions about boat pricing and trends

  Background:
    Given I am logged in as a pro user
    And I am on the market analysis page

  @smoke @p0
  Scenario: Display market analysis page
    Then the market analysis page should be visible
    And market insights should be displayed

  @p0
  Scenario: Market stats cards display
    Then the total listings stat card should be visible
    And the average price stat card should be visible
    And the new listings stat card should be visible
    And the price change stat card should be visible

  @p1
  Scenario: Navigate to trends tab
    When I click the trends tab
    Then the trends market tab should be active

  @p1
  Scenario: Navigate to segments tab
    When I click the segments tab
    Then the segments market tab should be active

  @p1
  Scenario: Navigate to opportunities tab
    When I click the opportunities tab
    Then the opportunities market tab should be active

  @p1
  Scenario: Timeframe filter works
    When I change the timeframe filter
    Then the market data should reflect the selected timeframe

  @p1
  Scenario: Refresh market data
    When I click the refresh button on market analysis
    Then the market data should be refreshed
