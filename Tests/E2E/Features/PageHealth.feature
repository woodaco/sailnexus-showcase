@e2e @admin @smoke @page-health
Feature: Page Health
  As a developer
  I want to ensure all application routes load without 404s or console errors
  So that users have a stable application experience

  Background:
    Given I am logged in as an admin

  @smoke @p0
  Scenario: Root app path loads without errors
    When I navigate to "/app"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Dashboard loads without errors
    When I navigate to "/app/dashboard"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Boat listings page loads without errors
    When I navigate to "/app/boats"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Comparison page loads without errors
    When I navigate to "/app/comparison"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Profile page loads without errors
    When I navigate to "/app/profile"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Settings page loads without errors
    When I navigate to "/app/settings"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Billing page loads without errors
    When I navigate to "/app/billing"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Analytics page loads without errors
    When I navigate to "/app/analytics"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Deals page loads without errors
    When I navigate to "/app/deals"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Notifications page loads without errors
    When I navigate to "/app/notifications"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Recommendations page loads without errors
    When I navigate to "/app/recommendations"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Submit listing page loads without errors
    When I navigate to "/app/submit-listing"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Market analysis page loads without errors
    When I navigate to "/app/market-analysis"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests

  @smoke @p0
  Scenario: Globe page loads without errors
    When I navigate to "/app/globe"
    Then the page should load with HTTP 200
    And there should be no console errors
    And there should be no failed network requests
