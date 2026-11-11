@e2e @admin @settings @config-importexport @p1
Feature: Admin — Configuration import / export
  As an administrator
  I want to move system configuration between environments
  So that I can promote tuning from dev → staging → production without hand-editing the database

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/settings/import-export"

  @smoke @p0
  Scenario: Page lists every section and exposes export + import controls
    Then I should see the configuration import / export heading
    And the configuration import / export page should expose the export download button
    And the configuration import / export page should list the "QualityThresholdsConfiguration" section

  @p1
  Scenario: Validate refuses to run on empty input
    Then the configuration import validate button should be disabled

  @p1
  Scenario: Pasted invalid JSON surfaces a parse error
    When I paste invalid JSON into the configuration import textarea
    And I click the configuration import validate button
    Then the configuration import parse error should be visible
