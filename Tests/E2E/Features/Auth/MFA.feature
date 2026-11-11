@e2e @auth @mfa @p0
Feature: Multi-Factor Authentication (MFA)
  As a security-conscious user of SailNexus
  I want to enable multi-factor authentication on my account
  So that my account is protected even if my password is compromised

  # MFA Setup Flow Scenarios
  @smoke @p0 @mfa-setup
  Scenario: User can initiate MFA setup
    Given I am logged in as a standard user
    And I am on the security settings page
    When I click Enable MFA
    Then I should see the MFA setup wizard
    And I should see a QR code for authenticator app
    And I should see a manual entry key

  @p0 @mfa-setup
  Scenario: User successfully enables MFA with valid code
    Given I am logged in as a standard user
    And I am on the security settings page
    And I have started MFA setup
    When I scan the QR code with my authenticator app
    And I enter a valid TOTP code from my authenticator
    And I click Verify and Enable
    Then I should see MFA enabled confirmation
    And I should see recovery codes displayed
    And I should be prompted to save recovery codes

  @p0 @mfa-setup
  Scenario: MFA setup fails with invalid code
    Given I am logged in as a standard user
    And I have started MFA setup
    When I enter an invalid TOTP code "000000"
    And I click Verify and Enable
    Then I should see an MFA verification error
    And MFA should not be enabled

  @p1 @mfa-setup
  Scenario: User can copy manual entry key
    Given I am logged in as a standard user
    And I have started MFA setup
    When I click Copy manual entry key
    Then I should see a confirmation that the key was copied
    And the key should be in my clipboard

  @p1 @mfa-setup
  Scenario: MFA setup wizard shows step-by-step instructions
    Given I am logged in as a standard user
    And I am on the security settings page
    When I click Enable MFA
    Then I should see step 1 "Install authenticator app"
    And I should see step 2 "Scan QR code or enter key"
    And I should see step 3 "Verify with code"

  @p1 @mfa-setup
  Scenario: User can cancel MFA setup
    Given I am logged in as a standard user
    And I have started MFA setup
    When I click Cancel MFA setup
    Then I should be returned to security settings
    And MFA should remain disabled

  # Login with MFA Enabled Scenarios
  @smoke @p0 @mfa-login
  Scenario: User with MFA enabled must enter code after password
    Given I have an account with MFA enabled
    And I am on the login page
    When I enter email "mfa-user@test.com"
    And I enter password "TestPassword123!"
    And I click Sign in
    Then I should see the MFA verification page
    And I should see a prompt to enter my authenticator code

  @p0 @mfa-login
  Scenario: Successful login with valid MFA code
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I enter a valid TOTP code from my authenticator
    And I click Verify
    Then I should be redirected to the dashboard
    And I should be logged in

  @p0 @mfa-login
  Scenario: Login fails with invalid MFA code
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I enter an invalid TOTP code "123456"
    And I click Verify
    Then I should see an MFA verification error
    And I should remain on the MFA verification page
    And I should see remaining attempts count

  @p0 @mfa-login
  Scenario: Account lockout after multiple failed MFA attempts
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I enter an invalid TOTP code 5 times
    Then I should see an account locked message
    And I should not be able to verify MFA
    And I should see the lockout duration

  @p1 @mfa-login
  Scenario: MFA code expires and user must enter new code
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I wait for the TOTP code to expire
    And I enter the expired TOTP code
    And I click Verify
    Then I should see an MFA verification error
    And I should be prompted to enter a new code

  @p1 @mfa-login
  Scenario: User can request code resend reminder
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I click "Having trouble?"
    Then I should see instructions for using recovery codes
    And I should see link to recovery code entry

  # MFA Code Validation Scenarios
  @p0 @mfa-validation
  Scenario: MFA code must be 6 digits
    Given I am on the MFA verification page
    When I enter TOTP code "12345"
    And I click Verify
    Then I should see a validation error for code length

  @p0 @mfa-validation
  Scenario: MFA code field only accepts numbers
    Given I am on the MFA verification page
    When I attempt to enter TOTP code "12ab34"
    Then the MFA code field should only contain "1234"

  @p1 @mfa-validation
  Scenario: MFA code field has auto-submit on complete entry
    Given I am on the MFA verification page
    When I enter the 6th digit of a valid TOTP code
    Then the verification should be submitted automatically

  @p1 @mfa-validation
  Scenario: MFA code accepts codes from adjacent time windows
    Given I have an account with MFA enabled
    And I am on the MFA verification page
    When I enter a TOTP code from 30 seconds ago
    And I click Verify
    Then the verification should succeed
    And I should be logged in

  # MFA Recovery Codes Scenarios
  @smoke @p0 @mfa-recovery @flaky
  Scenario: User can view recovery codes after MFA setup
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click View recovery codes
    And I verify my identity with password "TestPassword123!"
    Then I should see my remaining recovery codes count
    And I should be able to download recovery codes

  @p0 @mfa-recovery @flaky
  Scenario:User can login with recovery code
    Given I have an account with MFA enabled
    And I have entered valid credentials
    And I am on the MFA verification page
    When I click Use recovery code instead
    And I enter a valid recovery code
    And I click Verify
    Then I should be redirected to the dashboard
    And the used recovery code should be invalidated

  @p0 @mfa-recovery @flaky
  Scenario:Recovery code becomes invalid after use
    Given I have an account with MFA enabled
    And I have used recovery code "12345-67890"
    When I attempt to login with the same recovery code
    Then I should see an invalid recovery code error

  @p0 @mfa-recovery @flaky
  Scenario:User can generate new recovery codes
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click Generate new recovery codes
    And I verify my identity with TOTP code
    Then I should see new recovery codes
    And my old recovery codes should be invalidated
    And I should see warning about old codes

  @p1 @mfa-recovery @flaky
  Scenario:Warning shown when recovery codes are low
    Given I am logged in with MFA enabled
    And I have only 2 recovery codes remaining
    When I navigate to the security settings page
    Then I should see a warning about low recovery codes
    And I should see a prompt to generate new codes

  @p1 @mfa-recovery @flaky
  Scenario:User can download recovery codes as text file
    Given I am logged in with MFA enabled
    And I am viewing my recovery codes
    When I click Download recovery codes
    Then a text file should be downloaded
    And the file should contain my recovery codes

  @p1 @mfa-recovery @flaky
  Scenario:User can copy all recovery codes to clipboard
    Given I am logged in with MFA enabled
    And I am viewing my recovery codes
    When I click Copy all codes
    Then I should see a confirmation message
    And all recovery codes should be in my clipboard

  # MFA Disable Scenarios
  @p0 @mfa-disable
  Scenario: User can disable MFA with TOTP code
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click Disable MFA
    And I enter a valid TOTP code from my authenticator
    And I confirm the action
    Then MFA should be disabled
    And I should see a confirmation message
    And my recovery codes should be invalidated

  @p0 @mfa-disable
  Scenario: User can disable MFA with recovery code
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click Disable MFA
    And I enter a valid recovery code
    And I confirm the action
    Then MFA should be disabled

  @p1 @mfa-disable
  Scenario: MFA disable requires confirmation
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click Disable MFA
    Then I should see a warning about disabling MFA
    And I should be required to enter my code
    And I should be required to confirm the action

  @p1 @mfa-disable
  Scenario: MFA disable fails with invalid code
    Given I am logged in with MFA enabled
    And I am on the security settings page
    When I click Disable MFA
    And I enter an invalid TOTP code "000000"
    And I confirm the action
    Then I should see an MFA verification error
    And MFA should remain enabled

  # MFA Status Display Scenarios
  @p1 @mfa-status
  Scenario: Security settings show MFA status - enabled
    Given I am logged in with MFA enabled
    When I navigate to the security settings page
    Then I should see MFA status as "Enabled"
    And I should see when MFA was enabled
    And I should see the option to disable MFA

  @p1 @mfa-status
  Scenario: Security settings show MFA status - disabled
    Given I am logged in as a standard user
    When I navigate to the security settings page
    Then I should see MFA status as "Disabled"
    And I should see the option to enable MFA
    And I should see a recommendation to enable MFA

  @p2 @mfa-status
  Scenario: Security settings show last MFA verification time
    Given I am logged in with MFA enabled
    And I have verified MFA in this session
    When I navigate to the security settings page
    Then I should see when MFA was last verified

  # Error Handling Scenarios
  @p1 @mfa-errors
  Scenario: Network error during MFA verification shows appropriate message
    Given I am on the MFA verification page
    When the network connection is lost
    And I enter a valid TOTP code
    And I click Verify
    Then I should see a network error message
    And I should be able to retry verification

  @p1 @mfa-errors
  Scenario: Server error during MFA setup shows appropriate message
    Given I have started MFA setup
    When the server returns an error during setup
    Then I should see an error message
    And I should be able to retry MFA setup

  # Session and Token Scenarios
  @p1 @mfa-session
  Scenario: MFA verification creates secure session
    Given I have an account with MFA enabled
    When I complete login with valid MFA code
    Then my session should be marked as MFA verified
    And I should have access to MFA-protected features

  @p2 @mfa-session
  Scenario: Remember this device option
    Given I have an account with MFA enabled
    And I am on the MFA verification page
    When I check Remember this device for 30 days
    And I enter a valid TOTP code
    And I click Verify
    Then I should not be prompted for MFA on next login from this device

  @p2 @mfa-session
  Scenario: User can revoke remembered devices
    Given I am logged in with MFA enabled
    And I have devices marked as trusted
    When I navigate to the security settings page
    And I click Manage trusted devices
    Then I should see a list of trusted devices
    And I should be able to revoke trust from devices
