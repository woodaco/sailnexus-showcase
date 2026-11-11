@e2e @admin @operations @incidents @p1
Feature: Admin — Incidents
  As an administrator
  I want a live aggregate of what's currently broken
  So that I can triage failures without hunting through five separate dashboards

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/incidents"

  @smoke @p0
  Scenario: Page loads with severity tiles and an incidents list (or empty state)
    Then I should see the incidents heading
    And the incidents severity tiles should be visible

  @p1
  Scenario: Severity tile toggles the filter
    When I click the critical severity tile
    Then the critical severity tile should be filter-active
