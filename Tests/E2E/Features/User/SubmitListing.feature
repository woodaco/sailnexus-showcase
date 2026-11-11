@e2e @user @submit-listing @p1
Feature: Submit Listing
  As a registered user of SailNexus
  I want to submit a new boat listing
  So that I can list my boat for sale on the marketplace

  Background:
    Given I am logged in
    And I am on the submit listing page

  @smoke @p0
  Scenario: Display step 1 of submit form
    Then the submit listing page should be visible
    And step 1 of the form should be displayed
    And the step indicator should be visible

  @p0
  Scenario: Validation prevents advancing without required fields
    When I click the next button without filling required fields
    Then validation errors should be displayed

  @p1
  Scenario: Advance through form steps
    Given I fill in the required fields for step 1
    When I click the next button
    Then step 2 of the form should be displayed

  @p1
  Scenario: Back button returns to previous step
    Given I fill in the required fields for step 1
    And I click the next button
    When I click the previous button
    Then step 1 of the form should be displayed

  @p1
  Scenario: Progress indicator updates
    Then the step number should show "1"
    Given I fill in the required fields for step 1
    When I click the next button
    Then the step number should show "2"

  @p1
  Scenario: Submit button on final step
    Given I advance to the final step
    Then the submit button should be visible

  @p0
  Scenario: Page loads correctly
    Then the submit listing page container should be visible
