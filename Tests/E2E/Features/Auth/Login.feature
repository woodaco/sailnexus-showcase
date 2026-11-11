@e2e @auth @p0
Feature: User Login
  As a user of SailNexus
  I want to be able to log in to my account
  So that I can access my saved boats and preferences

  Background:
    Given I am on the login page

  @smoke @p0
  Scenario: Successful login with valid credentials
    When I enter email "e2e-user@test.com"
    And I enter password "TestPassword123!"
    And I click Sign in
    Then I should be redirected to the dashboard
    And I should be logged in

  @p0
  Scenario: Login fails with incorrect password
    When I enter email "e2e-user@test.com"
    And I enter password "WrongPassword123!"
    And I click Sign in
    Then I should see a login error
    And I should still be on the login page

  @p0
  Scenario: Login fails with non-existent email
    When I enter email "nonexistent@test.com"
    And I enter password "TestPassword123!"
    And I click Sign in
    Then I should see a login error
    And I should still be on the login page

  @p1
  Scenario: Login with empty email shows validation error
    When I enter password "TestPassword123!"
    And I click Sign in
    Then the email field should show a validation error

  @p1
  Scenario: Login with empty password shows validation error
    When I enter email "e2e-user@test.com"
    And I click Sign in
    Then the password field should show a validation error

  @p1
  Scenario: Login with invalid email format shows validation error
    When I enter email "invalid-email"
    And I enter password "TestPassword123!"
    And I click Sign in
    Then the email field should show a validation error

  @p1
  Scenario: User can navigate to registration from login page
    When I click the register link
    Then I should be on the "register" page

  @p1
  Scenario: User can navigate to forgot password
    When I click Forgot password
    Then I should be on the "forgot-password" page

  @p2
  Scenario: Remember me keeps user logged in
    When I enter email "e2e-user@test.com"
    And I enter password "TestPassword123!"
    And I check Remember me
    And I click Sign in
    Then I should be redirected to the dashboard
    # Note: Full remember me testing would require browser restart simulation
