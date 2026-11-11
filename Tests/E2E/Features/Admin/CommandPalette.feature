@e2e @admin @command-palette @p1
Feature: Admin — Command Palette
  As an administrator
  I want a Cmd-K command palette across the admin section
  So that I can jump to any admin page without hunting through the sidebar

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin"

  @smoke @p0
  Scenario: Cmd-K opens the palette and Escape closes it
    Then the admin command palette should be hidden
    When I press the keyboard shortcut to open the admin command palette
    Then the admin command palette should be visible
    When I press "Escape" on the admin command palette
    Then the admin command palette should be hidden

  @p1
  Scenario: Typing filters the palette down to matching pages
    When I press the keyboard shortcut to open the admin command palette
    And I type "scrapers" into the admin command palette
    Then the admin command palette should surface a result for "/admin/scrapers"

  @p2
  Scenario: Enter navigates to the active result
    When I press the keyboard shortcut to open the admin command palette
    And I type "moderation" into the admin command palette
    And I press "Enter" on the admin command palette
    Then the URL should be "/admin/moderation"
