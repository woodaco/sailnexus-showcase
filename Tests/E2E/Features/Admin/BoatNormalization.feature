@e2e @admin @intelligence @boat-normalization @p2
Feature: Admin — Boat Normalization
  As an administrator
  I want to preview and apply Make/Model normalization to all boats and listings
  So that historical casing variants collapse onto the canonical alias map

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/boat-normalization"

  @smoke @p1
  Scenario: Page renders preview stats
    Then I should see the boat normalization heading
    And I should see the boat normalization preview tiles

  @p2
  Scenario: Apply button requires the verify-text confirmation
    Given the boat normalization preview reports pending changes
    When I click the boat normalization apply button
    Then the boat normalization confirm dialog should be visible
    And the boat normalization confirm button should be disabled
    When I type "wrong" into the boat normalization verify input
    Then the boat normalization confirm button should be disabled
    When I clear and type "NORMALIZE" into the boat normalization verify input
    Then the boat normalization confirm button should be enabled
