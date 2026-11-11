@e2e @admin @scraper-config @scraping-behavior @p1
Feature: Admin — Scraping behavior
  As an administrator
  I want a typed editor for the scraping-behavior knobs
  So that I can re-tune timeouts and delays without editing the database directly

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/scraper-config/behavior"

  @smoke @p0
  Scenario: Page loads with the current configuration
    Then I should see the scraping behavior heading
    And the scraping behavior save bar should report up to date

  @p1
  Scenario: Editing a value marks the form dirty and enables save
    When I change the scraping behavior field "defaultPageTimeoutMs" to "75000"
    Then the scraping behavior save bar should report unsaved changes
    And the scraping behavior save button should be enabled

  @p1
  Scenario: Min delay greater than max delay refuses to save
    When I change the scraping behavior field "minRequestDelayMs" to "5000"
    And I change the scraping behavior field "maxRequestDelayMs" to "1000"
    And I click the scraping behavior save button
    Then the scraping behavior field "maxRequestDelayMs" should show an inline error
