@e2e @admin @llm @llm-activity @p1
Feature: Admin — Live LLM Activity dashboard
  As an administrator
  I want to see real-time LLM request lifecycle in the activity dashboard
  So that I can monitor what every LLM server is doing and intervene when needed

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/llm/activity"

  @smoke @p0
  Scenario: Dashboard renders heading, aggregates and server grid
    Then I should see the LLM activity heading
    And I should see the LLM aggregates panel
    And I should see either an LLM server card or the empty-state message

  @p1
  Scenario: Aggregates tiles render with numeric values
    Then the LLM aggregates panel should expose active, queued, t/s, and fails/60s tiles

  @p1
  Scenario: Event ticker exposes an aria-live log region
    Then the LLM event ticker should be an aria-live polite log region

  @p2
  Scenario: Connection state badge surfaces "live", "connecting…" or "auth required"
    Then the LLM connection-state badge should surface a known state

  @p2
  Scenario: Sidebar entry exists and uses non-jargon label
    When I open the admin sidebar
    Then the admin sidebar should expose the "Live LLM activity" link to "/admin/llm/activity"

  @p1 @diagnostics
  Scenario: Diagnostic overlay opens and surfaces store + backend pipeline state
    When I open the LLM activity diagnostic overlay
    Then the LLM diagnostic overlay should show the client store cardinalities
    And the LLM diagnostic overlay should show the backend pipeline state

  @p0 @diagnostics @lifecycle
  Scenario: Synthetic lifecycle injection populates server cards end-to-end
    When I inject a synthetic LLM lifecycle via the diagnostic overlay
    Then the LLM activity dashboard should render at least one server card within 10 seconds
    And the LLM event ticker should contain at least one event within 10 seconds
