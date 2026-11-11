# Data comes from E2EAdaptiveLearningSeeder (AdminAnalytics seed): rules,
# applications and an optimizer run shaped so the insight and
# recommendation providers produce cards from real rows.
@e2e @admin @intelligence @adaptive-learning @p2
Feature: Admin — Adaptive Learning
  As an administrator
  I want to inspect, deactivate, and optimize adaptive learning rules
  So that the scraper fleet's extraction quality keeps improving without me hunting through tables

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/adaptive-learning"

  @smoke @p1
  Scenario: All nine adaptive-learning tabs render real data
    Then I should see the adaptive learning tab strip with the 9 expected tabs
    And I should see the dashboard system stats card

  @p2
  Scenario: Configuration tab does not flash hardcoded defaults
    When I navigate to "/admin/adaptive-learning/configuration"
    Then I should NOT see hardcoded default values before hydration completes
    And after hydration the configuration form should reflect the persisted values

  @p2
  Scenario: Configuration round-trips persistently
    When I navigate to "/admin/adaptive-learning/configuration"
    And I change the LearningRate input to "0.25"
    And I click the configuration Save button
    Then I should see a "Configuration Updated" toast
    When I reload the page
    Then the LearningRate input should read "0.25"

  @p2
  Scenario: Reset button restores defaults via the real backend endpoint
    When I navigate to "/admin/adaptive-learning/configuration"
    And I click the configuration Reset button
    And I confirm the reset modal
    Then I should see a "Configuration Reset" toast
    And the LearningRate input should read "0.1"

  @p1
  Scenario: Deactivation opens a modal (no browser prompt)
    Given at least one active learning rule exists
    When I navigate to "/admin/adaptive-learning/rules"
    And I open the first active rule's detail page
    And I click the rule detail Deactivate button
    Then I should see the deactivation reason modal
    When I select category "PoorPerformance" in the deactivation modal
    And I type "automated test deactivation" into the deactivation reason field
    And I click the deactivation modal Confirm button
    Then the rule should display a deactivated banner showing "PoorPerformance"

  @p2
  Scenario: Scrapers tab shows live optimization progress
    Given at least one scraper with learning rules exists
    When I navigate to "/admin/adaptive-learning/scrapers"
    And I click the Optimize button on the first scraper card
    Then I should see the optimization progress indicator on that card
    And eventually I should see an "Optimization started" toast

  @p2
  Scenario: Insights tab can propose a rule via the Create Rule modal
    When I navigate to "/admin/adaptive-learning/insights"
    And insights are available
    And I click "Create rule from this insight" on the first insight
    Then I should see the Create Rule From Insight modal
    When I fill in valid rule details and submit
    Then I should see a "Rule proposed" toast

  @p2
  Scenario: Recommendations can be accepted
    When I navigate to "/admin/adaptive-learning/recommendations"
    And recommendations are available
    And I click Accept on the first recommendation
    Then that recommendation should leave the list
