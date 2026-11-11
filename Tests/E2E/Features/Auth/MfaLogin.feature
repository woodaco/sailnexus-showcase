@e2e @auth @mfa @smoke @p0
Feature: MFA login happy path (T-0309)
  As a SailNexus user with MFA enabled
  I want to log in with my password and a valid TOTP code
  So that I land on the dashboard with my display name shown

  Background:
    Given a seeded MFA-enabled test user exists for the happy-path login scenario

  @smoke @p0 @auth
  Scenario: Login then MFA challenge then dashboard with seeded display name
    Given I navigate to the login page for the MFA happy-path scenario
    When I submit the seeded MFA user email and password on the login form
    Then the MFA challenge prompt should appear for the seeded MFA user
    When I submit a valid TOTP code generated from the seeded MFA fixture secret
    Then I should land on the app dashboard URL after MFA validation
    And the dashboard user menu should display the seeded MFA user display name
