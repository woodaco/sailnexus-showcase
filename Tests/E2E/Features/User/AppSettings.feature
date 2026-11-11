@e2e @user @settings @p0
Feature: App Settings
  As a registered user of SailNexus
  I want to configure my application settings
  So that I can personalize my experience and manage my account

  Background:
    Given I am logged in
    And I am on the settings page

  @smoke @p0
  Scenario: Display settings page
    Then I should see the settings page

  @p0
  Scenario: Settings navigation sections visible
    Then I should see the settings navigation sections

  @p0
  Scenario: Navigate to notifications section
    When I click the notifications settings section
    Then I should see the notifications settings content

  @p0
  Scenario: Navigate to preferences section
    When I click the preferences settings section
    Then I should see the preferences settings content

  @p0
  Scenario: Navigate to security section
    When I click the security settings section
    Then I should see the security settings content

  @p1
  Scenario: Navigate to privacy section
    When I click the privacy settings section
    Then I should see the privacy settings content

  @p1
  Scenario: Toggle email notifications
    When I click the notifications settings section
    And I toggle the email notifications switch
    Then the email notifications toggle should change state

  @p1
  Scenario: Toggle push notifications
    When I click the notifications settings section
    And I toggle the push notifications switch
    Then the push notifications toggle should change state

  @p1
  Scenario: Change currency preference
    When I click the preferences settings section
    And I select currency "EUR"
    Then the currency select should show "EUR"

  @p1
  Scenario: Change length unit preference
    When I click the preferences settings section
    And I select length unit "meters"
    Then the length unit should show "meters"

  @p1
  Scenario: Change theme preference
    When I click the preferences settings section
    And I select theme "dark"
    Then the theme should be set to "dark"

  @p0
  Scenario: Save preferences
    When I click the preferences settings section
    And I select currency "EUR"
    And I click save settings
    Then I should see a settings saved success message

  @p1
  Scenario: Password change form display
    When I click the security settings section
    Then I should see the change password form

  @p1
  Scenario: Password strength meter in settings
    When I click the security settings section
    And I enter settings new password "TestPass1!"
    Then I should see the password strength indicator

  # @destructive: this scenario actually mutates the seeded user's password
  # against the real backend, so the post-scenario hook needs to re-seed
  # before the next scenario runs (otherwise subsequent logins fail with
  # the original password).
  @p1 @destructive
  Scenario: Successful password change
    When I click the security settings section
    And I enter settings current password "TestPassword123!"
    And I enter settings new password "NewSecurePassword456!"
    And I enter settings confirm password "NewSecurePassword456!"
    And I click change password button
    Then I should see the password change success message

  @p2
  Scenario: Export data button
    When I click the privacy settings section
    And I click the export data button
    Then I should see the export data confirmation

  @p2
  Scenario: Delete account modal
    When I click the privacy settings section
    And I click the delete account button
    Then I should see the delete account confirmation modal
    And I should see the type to confirm input
