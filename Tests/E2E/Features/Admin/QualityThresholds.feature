@e2e @admin @scraper-config @quality-thresholds @p1
Feature: Admin — Quality thresholds
  As an administrator
  I want a typed editor for quality threshold gates
  So that I can tune extraction approval / review / rejection without poking the database

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/scraper-config/quality"

  @smoke @p0
  Scenario: Page loads with the current thresholds
    Then I should see the quality thresholds heading
    And the quality thresholds save bar should report up to date

  @p1
  Scenario: Editing a value marks the form dirty and enables save
    When I change the quality threshold "sailboatQualityThreshold" to "30"
    Then the quality thresholds save bar should report unsaved changes
    And the quality thresholds save button should be enabled

  @p1
  Scenario: Inverted extraction tiers refuse to save
    When I change the quality threshold "extractionReviewThreshold" to "0.2"
    And I click the quality thresholds save button
    Then the quality threshold field "extractionReviewThreshold" should show an inline error
