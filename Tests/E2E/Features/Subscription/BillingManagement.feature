@e2e @subscription @billing @p0
Feature: Billing Management
  As a subscribed user of SailNexus
  I want to manage my billing and subscription
  So that I can control my payment methods and plan details

  Background:
    Given I am logged in as a pro user
    And I am on the billing page

  @smoke @p0
  Scenario: Display billing page
    Then I should see the billing page
    And I should see the current plan section

  @smoke @p0
  Scenario: Payment methods are managed on Stripe's hosted portal
    Then I should see the Stripe billing portal button
    And I should not see any card input fields

  @p0
  Scenario: Cancel subscription shows dialog
    When I click the cancel subscription button
    Then I should see the cancellation dialog

  @p0
  Scenario: Cancel retention offer display
    When I click the cancel subscription button
    Then I should see the retention offer

  @p1
  Scenario: Keep subscription from dialog
    When I click the cancel subscription button
    And I click keep subscription
    Then the cancellation dialog should be closed

  @p1
  Scenario: Confirm subscription cancellation
    When I click the cancel subscription button
    And I click confirm cancellation
    Then I should see the cancellation success message

  @p1
  Scenario: Manage payment methods opens the Stripe billing portal
    When I click manage payment methods
    Then I should be sent to the Stripe billing portal

  @p1
  Scenario: Change plan shows dialog
    When I click change plan on billing
    Then I should see the change plan dialog

  @p1
  Scenario: Downgrade shows confirmation
    When I click change plan on billing
    And I select the free plan on billing
    Then I should see the downgrade confirmation

  @p1
  Scenario: View billing history
    Then I should see the billing history section
    And I should see billing history rows

  @p1
  Scenario: Reactivate cancelled subscription
    Given the subscription status is cancelled
    Then I should see the reactivate button
    When I click the reactivate button
    Then I should see the reactivation success message

  @p0
  Scenario: Current plan details display
    Then I should see the plan name displayed
    And I should see the plan price displayed

  @p1
  Scenario: Accept retention offer
    When I click the cancel subscription button
    And I click accept retention offer
    Then the cancellation dialog should be closed

  @p2
  Scenario: Billing page requires authentication
    Given I am not logged in
    When I navigate to the billing page directly
    Then I should be redirected to the login page
