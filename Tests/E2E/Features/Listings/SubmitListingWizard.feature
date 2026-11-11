@e2e @user @listings @submit-listing-wizard @p2 @qa
Feature: Submit Listing Wizard Full Happy Path
  As a registered user of SailNexus
  I want to walk the full 7-step submit-listing wizard end to end
  So that I can confirm a complete listing submission produces a confirmation

  Background:
    Given I am logged in
    And the submit listing wizard API is mocked

  @smoke @p2
  Scenario: Walk all 7 wizard steps and submit
    Given I seed a complete listing wizard draft at step 1
    And I open the submit listing wizard
    Then the submit listing wizard step indicator shows "1"
    When I advance the submit listing wizard to step 2
    Then the submit listing wizard step indicator shows "2"
    When I advance the submit listing wizard to step 3
    Then the submit listing wizard step indicator shows "3"
    When I advance the submit listing wizard to step 4
    Then the submit listing wizard step indicator shows "4"
    When I advance the submit listing wizard to step 5
    Then the submit listing wizard step indicator shows "5"
    When I advance the submit listing wizard to step 6
    Then the submit listing wizard step indicator shows "6"
    When I advance the submit listing wizard to step 7
    Then the submit listing wizard step indicator shows "7"
    And the submit listing wizard submit button is visible
    When I submit the submit listing wizard
    Then the submit listing wizard confirmation should appear

  @p2
  Scenario: Wizard step 1 basic info fields are present
    Given I open the submit listing wizard
    Then the submit listing wizard basic info fields should be visible

  @p2
  Scenario: Final review step exposes submit affordance
    Given I seed a complete listing wizard draft at step 7
    And I open the submit listing wizard
    Then the submit listing wizard step indicator shows "7"
    And the submit listing wizard submit button is visible
