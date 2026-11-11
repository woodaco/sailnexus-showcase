@e2e @user @notifications @p1
Feature: Notifications Center
  As a registered user of SailNexus
  I want to manage my notification settings and view alerts
  So that I can stay informed about price changes and new listings

  Background:
    Given I am logged in
    And I am on the notifications page

  @smoke @p0
  Scenario: Display notifications page
    Then I should see the notifications page

  @p0
  Scenario: Show notification tabs
    Then I should see the inbox tab
    And I should see the overview tab
    And I should see the alerts tab
    And I should see the devices tab
    And I should see the preferences tab

  @p0
  Scenario: Overview tab shows stats
    When I click the overview tab
    Then I should see the overview stats displayed

  @p1
  Scenario: Navigate to price alerts tab
    When I click the alerts tab
    Then the alerts tab content should be displayed

  @p1
  Scenario: Navigate to devices tab
    When I click the devices tab
    Then the devices tab content should be displayed
    And I should see the register device button

  @p1
  Scenario: Navigate to preferences tab
    When I click the preferences tab
    Then the preferences tab content should be displayed

  @p1
  Scenario: Save notification preferences
    When I click the preferences tab
    And I click save notification settings
    Then I should see a success notification

  @p1
  Scenario: Inbox tab is shown by default
    Then the inbox tab content should be displayed

  @p1
  Scenario: Navigate to overview tab
    When I click the overview tab
    Then the overview tab content should be displayed

  @p1
  Scenario: Quick actions visible on overview
    When I click the overview tab
    Then I should see the quick actions section

  @p2
  Scenario: Tab parameter in URL
    When I navigate to the notifications page with tab parameter "devices"
    Then the devices tab should be active
