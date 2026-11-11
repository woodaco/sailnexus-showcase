@e2e @user @profile @p0
Feature: User Profile Management
  As a registered user of SailNexus
  I want to manage my profile and account settings
  So that I can keep my information up to date and control my preferences

  Background:
    Given I am logged in
    And I am on the profile page

  @smoke @p0
  Scenario: View profile information
    Then I should see my email address
    And I should see my display name
    And I should see my account type
    And I should see my member since date

  @smoke @p0
  Scenario: Update display name
    When I click Edit Profile
    And I change my display name to "John Sailor"
    And I save profile changes
    Then I should see a success notification
    And my display name should be "John Sailor"

  @p0
  Scenario: Update email address
    When I click Edit Profile
    And I change my email to "newemail@example.com"
    And I enter my password for verification
    And I save profile changes
    Then I should see a verification email sent message
    And my email should remain unchanged until verified

  # @destructive: actually changes the seeded user's password against the
  # real backend, so subsequent scenarios in the feature need a re-seed
  # to log in with the original password.
  @p0 @destructive
  Scenario: Change password successfully
    When I click Change Password
    And I enter my current password "OldPassword123!"
    And I enter new password "NewPassword456!"
    And I confirm new password "NewPassword456!"
    And I submit password change
    Then I should see a success notification
    And I should be able to login with the new password

  @p0
  Scenario: Change password with incorrect current password
    When I click Change Password
    And I enter my current password "WrongPassword!"
    And I enter new password "NewPassword456!"
    And I confirm new password "NewPassword456!"
    And I submit password change
    Then I should see an error message about incorrect current password

  @p1
  Scenario: Update phone number
    When I click Edit Profile
    And I change my phone number to "+1 (555) 123-4567"
    And I save profile changes
    Then I should see a success notification
    And my phone number should be "+1 (555) 123-4567"

  @p1
  Scenario: Update location preferences
    When I click Edit Profile
    And I set my preferred location to "Florida, USA"
    And I save profile changes
    Then I should see a success notification
    And my location preference should be "Florida, USA"

  @p1
  Scenario: Enable email notifications
    When I navigate to notification preferences
    And I enable "New boat matches" email notifications
    And I enable "Price drop alerts" email notifications
    And I save notification preferences
    Then I should see a success notification
    And my notification settings should be saved

  @p1
  Scenario: Disable email notifications
    When I navigate to notification preferences
    And I disable all email notifications
    And I save notification preferences
    Then I should see a success notification
    And all email notifications should be disabled

  @p1
  Scenario: Set notification frequency
    When I navigate to notification preferences
    And I set email notification frequency to "Daily digest"
    And I save notification preferences
    Then I should see a success notification
    And my notification frequency should be "Daily digest"

  @p1
  Scenario: Update search preferences
    When I navigate to search preferences
    And I set default search radius to 100 miles
    And I set preferred currency to "EUR"
    And I set preferred length unit to "meters"
    And I save preferences
    Then I should see a success notification
    And my search preferences should be updated

  @p1
  Scenario: Update boat preferences
    When I navigate to boat preferences
    And I select preferred boat types:
      | Boat Type   |
      | Sailboat    |
      | Catamaran   |
    And I set preferred length range to 35ft to 50ft
    And I save preferences
    Then I should see a success notification
    And my boat preferences should be saved

  @p1
  Scenario: View account activity history
    When I navigate to account activity
    Then I should see my recent login history
    And I should see device information
    And I should see login timestamps

  @p2
  Scenario: Enable two-factor authentication
    When I navigate to security settings
    And I click Enable Two-Factor Authentication
    And I scan the QR code with my authenticator app
    And I enter the verification code
    Then two-factor authentication should be enabled
    And I should see backup codes

  @p2
  Scenario: Disable two-factor authentication
    Given I have two-factor authentication enabled
    When I navigate to security settings
    And I click Disable Two-Factor Authentication
    And I enter my password for verification
    And I enter the current 2FA code
    Then two-factor authentication should be disabled

  @p2
  Scenario: Generate new backup codes
    Given I have two-factor authentication enabled
    When I navigate to security settings
    And I click Generate New Backup Codes
    And I confirm the action
    Then I should see new backup codes
    And old backup codes should be invalidated

  @p2
  Scenario: Connect social account when the provider is not configured
    Given I have no connected Google account
    When I navigate to connected accounts
    And I click Connect Google Account
    Then I should be told that Google sign-in is not configured
    When I go back from the account link error page
    Then my Google account should be unlinked

  @p2
  Scenario: Disconnect social account
    Given I have a connected Google account
    When I navigate to connected accounts
    And I click Disconnect Google Account
    Then my Google account should be unlinked

  @p2
  Scenario: Export my data
    When I navigate to privacy settings
    And I click Export My Data
    And I confirm the export request
    Then I should see a confirmation that my data export is being prepared
    And I should receive an email with download link when ready

  # @destructive: actually deletes the seeded user via the real backend,
  # so every subsequent scenario in the feature needs a re-seed to log in.
  @p2 @reset @destructive
  Scenario: Delete account
    When I navigate to account settings
    And I click Delete Account
    And I enter my password for confirmation
    And I type "DELETE" to confirm
    And I submit account deletion
    Then I should see a confirmation message
    And I should be logged out
    And I should not be able to login with my old credentials

  @p2 @reset
  Scenario: Cancel account deletion during grace period
    Given I have requested account deletion
    When I login during the grace period
    Then I should see an account scheduled for deletion warning
    And I should have the option to cancel deletion
    When I click Cancel Deletion
    Then my account should be restored
    And the deletion request should be cancelled

  @p2
  Scenario: Update profile picture
    When I click on my profile picture
    And I upload a new profile picture "avatar.jpg"
    And I crop and confirm the image
    Then I should see a success notification
    And my profile picture should be updated

  @p2
  Scenario: Remove profile picture
    Given I have a profile picture set
    When I click on my profile picture
    And I click Remove Picture
    And I confirm the removal
    Then my profile picture should be removed
    And a default avatar should be shown

  @p2
  Scenario: Password validation requirements
    When I click Change Password
    And I enter my current password correctly
    And I enter new password "weak"
    And I confirm new password "weak"
    And I submit password change
    Then I should see password requirements not met error
    And I should see the password requirements list

  @p2
  Scenario: Session management
    When I navigate to security settings
    And I view active sessions
    Then I should see all my active sessions
    And I should see device and location information
    When I click Sign Out All Other Sessions
    Then other sessions should be terminated
    And I should remain logged in on current session
