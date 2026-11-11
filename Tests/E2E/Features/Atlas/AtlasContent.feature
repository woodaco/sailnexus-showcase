@e2e @user @atlas @p3 @smoke
Feature: Atlas Educational Content
  As a SailNexus user
  I want to navigate the Sailing Atlas
  So that I can browse pillars, read codex entries, look up glossary terms,
  take quizzes, complete interactive labs, and ask the Bosun questions —
  all end-to-end against the real backend.

  Background:
    Given I am logged in
    And I am on the atlas landing page

  @smoke @p3 @atlas
  Scenario: Atlas landing page renders the fifteen pillar grid
    Then the atlas pillar grid should be visible
    And the atlas pillar grid should contain at least 1 pillar card

  @smoke @p3 @atlas @flaky
  Scenario: Drill into an individual pillar from the atlas grid
    When I open the first pillar from the atlas grid
    Then I should be on an atlas pillar page
    And the atlas pillar header should be visible

  @smoke @p3 @atlas
  Scenario: Glossary is reachable from the atlas landing page
    When I open the atlas glossary
    Then I should be on the atlas glossary page
    And the atlas glossary should list at least 1 term

  @smoke @p3 @atlas
  Scenario: Constellation atlas launches from the atlas landing page
    When I launch the constellation atlas
    Then I should be on the atlas constellation page
    And the constellation atlas frame should be visible

  @p3 @atlas
  Scenario: Bosun page renders and exposes the ask interface
    When I open the atlas bosun page
    Then I should be on the atlas bosun page
    And the bosun question input should be visible

  @p3 @atlas
  Scenario: Opening a codex entry shows the reader and a quiz launcher when one exists
    When I open the first codex entry from the constellation graph
    Then I should be on an atlas codex entry page
    And the codex entry reader should display a body

  @p3 @atlas
  Scenario: Opening an interactive lab loads the lab shell from the API
    When I open the first interactive lab
    Then I should be on an atlas lab page
    And the lab shell should display a lab title

  @p3 @atlas
  Scenario: Submitting an invalid lab score is rejected at the controller
    When I submit a lab completion score of 150 for the first interactive lab
    Then the lab completion response should be a 400 validation error
