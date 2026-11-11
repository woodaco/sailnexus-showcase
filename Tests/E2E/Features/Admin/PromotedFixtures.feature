@e2e @admin @scrapers @promoted-fixtures @p1
Feature: Admin — Promoted Fixtures
  As an administrator
  I want to manage fixtures promoted from moderator-approved scrapes
  So that I can invalidate stale fixtures or retry failed captures from one place

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/scrapers/promoted-fixtures"

  @smoke @p0
  Scenario: Page renders with filters and the fixtures section
    Then I should see the promoted fixtures heading
    And I should see the promoted fixtures status filters
    And I should see the promoted fixtures table or its empty state

  @p1
  Scenario: Status filter pills are interactive
    When I click the promoted fixtures status filter "Failed"
    Then the "Failed" status filter should be selected

  @p1
  Scenario: Invalidate dialog opens with a reason field
    Given there is at least one captured promoted fixture
    When I click the invalidate button for the first promoted fixture
    Then the promoted fixtures invalidate dialog should be visible
    And the invalidate dialog should expose a reason textarea
    When I click the invalidate dialog cancel button
    Then the promoted fixtures invalidate dialog should be hidden

  @p2
  Scenario: Retry button is only shown for retryable fixtures
    Then every promoted fixtures retry button should belong to a Failed or Pending row
