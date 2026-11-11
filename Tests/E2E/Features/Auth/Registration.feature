@e2e @auth @p0
Feature: User Registration
  As a new user of SailNexus
  I want to be able to create an account
  So that I can access all features of the platform

  Background:
    Given I am on the registration page

  @smoke @p0
  Scenario: Successful registration with valid data
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "new-user@example.com"
    And I enter registration password "SecurePassword123!"
    And I confirm password "SecurePassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a registration success message
    And I should be redirected to verification page

  @p0
  Scenario: Registration with valid data using table format
    When I register with:
      | First Name | Last Name | Email                    | Password           |
      | Jane       | Mariner   | jane.mariner@example.com | StrongPass456!     |
    Then I should see a registration success message

  @p0
  Scenario: Registration fails with existing email
    Given a user with email "existing-user@test.com" already exists
    When I enter first name "Duplicate"
    And I enter last name "User"
    And I enter registration email "existing-user@test.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a registration error
    And I should see a validation error for "email" with message "already registered"

  # Password Strength Validation Scenarios
  @p0 @password-validation
  Scenario: Password too short fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "Short1!"
    And I confirm password "Short1!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"
    And I should see password strength indicator showing "good"

  @p0 @password-validation
  Scenario: Password without uppercase fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "alllowercase123!"
    And I confirm password "alllowercase123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"
    And I should see password strength indicator showing "good"

  @p0 @password-validation
  Scenario: Password without lowercase fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "ALLUPPERCASE123!"
    And I confirm password "ALLUPPERCASE123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"
    And I should see password strength indicator showing "good"

  @p0 @password-validation
  Scenario: Password without numbers fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "NoNumbersHere!"
    And I confirm password "NoNumbersHere!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"
    And I should see password strength indicator showing "good"

  @p0 @password-validation
  Scenario: Password without special characters fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "NoSpecialChars123"
    And I confirm password "NoSpecialChars123"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"
    And I should see password strength indicator showing "good"

  @p1 @password-validation
  Scenario: Password strength indicator shows weak strength
    When I enter registration password "abc123"
    Then I should see password strength indicator showing "weak"

  @p1 @password-validation
  Scenario: Password strength indicator shows strong password
    When I enter registration password "V3ryStr0ng&Secure!P@ssw0rd"
    Then I should see password strength indicator showing "strong"

  @p0 @password-validation
  Scenario: Password confirmation mismatch fails validation
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "SecurePassword123!"
    And I confirm password "DifferentPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "confirm password" with message "do not match"

  # Required Field Validation Scenarios
  @p0 @required-fields
  Scenario: Registration with empty first name fails
    When I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "first name"

  @p0 @required-fields
  Scenario: Registration with empty last name fails
    When I enter first name "John"
    And I enter registration email "test@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "last name"

  @p0 @required-fields
  Scenario: Registration with empty email fails
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email"

  @p0 @required-fields
  Scenario: Registration with empty password fails
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "password"

  @p0 @required-fields
  Scenario: Registration without accepting terms fails
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "test@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I click Register
    Then I should see a validation error for "terms"

  # Email Format Validation Scenarios
  @p0 @email-validation
  Scenario: Registration with invalid email format - no @ symbol
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalidemail.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email" with message "valid email"

  @p0 @email-validation
  Scenario: Registration with invalid email format - no domain
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalid@"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email"

  @p0 @email-validation
  Scenario: Registration with invalid email format - no TLD
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalid@domain"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email"

  @p1 @email-validation
  Scenario: Registration with email containing spaces
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalid email@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email"

  @p1 @email-validation
  Scenario: Registration with email containing special characters
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalid<>@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "email"

  # Navigation Scenarios
  @p1
  Scenario: User can navigate to login from registration page
    When I click the login link from registration
    Then I should be on the "login" page

  @p2
  Scenario: Registration form preserves data after validation error
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "invalid-email"
    And I enter registration password "ValidPassword123!"
    And I click Register
    Then the first name field should contain "John"
    And the last name field should contain "Sailor"

  @p2 @accessibility
  Scenario: Registration form is accessible with keyboard navigation
    When I press Tab to navigate through the form
    Then the focus order should be logical
    And all form fields should be keyboard accessible

  # Edge Cases
  @p1 @edge-cases
  Scenario: Registration with very long name
    When I enter first name "ThisIsAVeryLongFirstNameThatExceedsNormalLimitsAndKeepsGoing"
    And I enter last name "ThisIsAVeryLongLastNameThatExceedsNormalLimitsAndKeepsGoing"
    And I enter registration email "longname@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a validation error for "first name" with message "too long"

  @p1 @edge-cases
  Scenario: Registration with unicode characters in name
    When I enter first name "Jean-Pierre"
    And I enter last name "Mueller"
    And I enter registration email "unicode@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a registration success message

  @p2 @edge-cases
  Scenario: Registration with plus sign in email (subaddressing)
    When I enter first name "John"
    And I enter last name "Sailor"
    And I enter registration email "user+tag@example.com"
    And I enter registration password "ValidPassword123!"
    And I confirm password "ValidPassword123!"
    And I accept the terms and conditions
    And I click Register
    Then I should see a registration success message
