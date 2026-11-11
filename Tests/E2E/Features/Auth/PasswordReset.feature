@e2e @auth @password-reset @p0
Feature: Password Reset
  As a user of SailNexus
  I want to be able to reset my password
  So that I can regain access to my account if I forget my credentials

  @smoke @p0
  Scenario: Display forgot password form
    Given I am on the forgot password page
    Then I should see the forgot password form
    And I should see the email input on forgot password
    And I should see the submit button on forgot password

  @smoke @p0
  Scenario: Submit with valid email
    Given I am on the forgot password page
    When I enter forgot password email "user@example.com"
    And I click send reset link
    Then I should see the forgot password success state
    And I should see the submitted email displayed

  @p0
  Scenario: Submit with invalid email format
    Given I am on the forgot password page
    When I enter forgot password email "notanemail"
    Then the forgot password submit button should be disabled

  @p0
  Scenario: Success state shows correct email
    Given I am on the forgot password page
    When I enter forgot password email "test@sailnexus.com"
    And I click send reset link
    Then the displayed email should be "test@sailnexus.com"

  @p1
  Scenario: Try again resets form
    Given I am on the forgot password page
    When I enter forgot password email "user@example.com"
    And I click send reset link
    And I click try again
    Then I should see the forgot password form

  @p1
  Scenario: Back to login link works
    Given I am on the forgot password page
    When I click back to login
    Then I should be on the "login" page

  @smoke @p0
  Scenario: Display reset password form with valid token
    Given I am on the reset password page with a valid token
    Then I should see the reset password form

  @p0
  Scenario: Invalid token shows error state
    Given I am on the reset password page without a token
    Then I should see the invalid token message

  @p1
  Scenario: Password strength meter updates
    Given I am on the reset password page with a valid token
    When I enter reset password "weak"
    Then I should see password strength label "weak"
    When I enter reset password "V3ryStr0ng&Secure!P@ss"
    Then I should see password strength label "strong"

  @p1
  Scenario: Password match indicator shows
    Given I am on the reset password page with a valid token
    When I enter reset password "SecurePassword123!"
    And I enter reset confirm password "SecurePassword123!"
    Then I should see the password match indicator

  @p1
  Scenario: Successful password reset
    Given I am on the reset password page with a valid token
    When I enter reset password "NewSecurePassword123!"
    And I enter reset confirm password "NewSecurePassword123!"
    And I click reset password submit
    Then I should see the reset password success state

  @p1
  Scenario: Submit disabled when passwords don't match
    Given I am on the reset password page with a valid token
    When I enter reset password "SecurePassword123!"
    And I enter reset confirm password "DifferentPassword456!"
    Then the reset password submit button should be disabled
