@e2e @smoke @p1 @boats @comparison
Feature: Boat Detail and Comparison Audit
  As an authenticated SailNexus user
  I want a complete audit of the boat detail page and the comparison flow
  So that picking a boat, reviewing its specs, and comparing it against others
  all work reliably end-to-end

  Background:
    Given I am logged in
    And the audit boat detail and comparison APIs are mocked
    And I open the public boat listings page for the audit
    And I should see at least 3 boats for the audit

  @smoke @p1 @boats @comparison
  Scenario: Audit boat detail renders specs, gallery, similar boats and back button
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    And the audit boat title should be visible
    And the audit specifications section should be visible
    And the audit image gallery should be visible
    And the audit similar boats section should be present
    And the audit back button should be visible
    When I click the audit back button
    Then I should return to the public boat listings page for the audit

  @smoke @p1 @boats @comparison
  Scenario: Audit add to compare from detail navigates to comparison with the boat
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    When I click the audit add-to-compare button on the detail page
    And I open the audit comparison page directly
    Then the audit comparison page should be displayed
    And the audit comparison should contain 1 boat

  @smoke @p1 @boats @comparison
  Scenario: Audit comparison page enforces 3-boat cap and exposes print/PDF action
    When I add the audit boat at position 1 to comparison
    And I add the audit boat at position 2 to comparison
    And I add the audit boat at position 3 to comparison
    Then the audit selection count should be 3 boats
    When I attempt to add a 4th audit boat to comparison
    Then the audit selection count should still be 3 boats
    When I open the audit comparison page directly
    Then the audit comparison page should be displayed
    And the audit comparison should contain 3 boats
    And the audit print/PDF button should be visible

  @p1 @boats @comparison
  Scenario: Audit style similarity card renders for two-boat comparison
    When I add the audit boat at position 1 to comparison
    And I add the audit boat at position 2 to comparison
    Then the audit selection count should be 2 boats
    When I open the audit comparison page directly
    Then the audit comparison page should be displayed
    And the audit comparison should contain 2 boats
    And the audit style similarity card should be visible
    And the audit print/PDF button should be visible

  @p2 @boats @gallery @keyboard
  Scenario: Audit hero gallery supports keyboard navigation (Arrow, Home, End)
    Given the audit gallery has 5 images mocked
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    And the audit image gallery should be visible
    When I focus the audit hero gallery region
    Then the audit gallery selected index should be 0
    When I press the audit gallery key "ArrowRight"
    Then the audit gallery selected index should be 1
    When I press the audit gallery key "ArrowRight"
    Then the audit gallery selected index should be 2
    When I press the audit gallery key "ArrowLeft"
    Then the audit gallery selected index should be 1
    When I press the audit gallery key "End"
    Then the audit gallery selected index should be 4
    When I press the audit gallery key "Home"
    Then the audit gallery selected index should be 0

  @p2 @boats @specs
  Scenario: Audit spec tabs always visible with No data fallback per tab
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    And the audit specifications section should be visible
    And the audit spec tab "Dimensions" should be visible
    And the audit spec tab "Construction" should be visible
    And the audit spec tab "Systems" should be visible
    And the audit spec tab "Performance" should be visible
    When I click the audit spec tab "Performance"
    Then the audit spec tab no-data fallback for "Performance" should be visible
    When I click the audit spec tab "Dimensions"
    Then the audit spec tab no-data fallback for "Dimensions" should not be visible

  @p2 @boats @similar
  Scenario: Audit similar boats horizontal scroller renders at most 6 cards
    Given the audit similar boats endpoint returns 8 boats
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    And the audit similar boats section should be present
    And the audit similar boats card count should be 6
    And the audit similar boats container should be horizontally scrollable

  @p2 @boats @print
  Scenario: Audit detail page Download PDF button triggers window.print
    When I select the first boat for the audit
    Then the audit boat detail page should be displayed at /app/boat-listings/<id>
    And the audit detail-page Download PDF button should be visible
    When I install the audit window.print spy
    And I click the audit detail-page Download PDF button
    Then the audit window.print spy should have been called
