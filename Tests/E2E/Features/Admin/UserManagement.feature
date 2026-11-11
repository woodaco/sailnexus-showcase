@e2e @admin @users @p1
Feature: User Management
  As an administrator of SailNexus
  I want to manage user accounts
  So that I can control access and maintain user records

  Background:
    Given I am logged in as an admin
    And I am on the user management page

  @smoke @p0
  Scenario: View user list
    Then I should see the users list
    And I should see at least one user
    And each user should display email, role, and status

  @p0
  Scenario: Search users by email
    Given there is a user with email "e2e-user@test.com"
    When I search for "e2e-user@test.com"
    Then I should see the user "e2e-user@test.com" in the results
    And the search results should be filtered

  @p0
  Scenario: Search users by name
    Given there is a user with name "E2E User"
    When I search for "E2E User"
    Then I should see the user "E2E User" in the results

  @p1
  Scenario: View user details
    Given there is a user with email "e2e-user@test.com"
    When I click on the user "e2e-user@test.com"
    Then I should see the user details panel
    And I should see the user's email
    And I should see the user's registration date
    And I should see the user's role
    And I should see the user's account status

  @p1
  Scenario: Edit user role to Pro
    Given there is a standard user with email "e2e-basic@test.com"
    When I click on the user "e2e-basic@test.com"
    And I click the edit role button
    And I select role "Pro"
    And I click save changes
    Then the user "e2e-basic@test.com" should have role "Pro"

  @p1
  Scenario: Edit user role to Admin
    Given there is a standard user with email "e2e-basic@test.com"
    When I click on the user "e2e-basic@test.com"
    And I click the edit role button
    And I select role "Admin"
    And I click save changes
    Then the user "e2e-basic@test.com" should have role "Admin"

  @p1 @reset
  Scenario: Disable user account
    Given there is an active user with email "e2e-basic@test.com"
    When I click the disable button for user "e2e-basic@test.com"
    Then the user "e2e-basic@test.com" should have status "Disabled"

  @p1 @reset
  Scenario: Enable disabled user account
    Given there is a disabled user with email "e2e-disabled@test.com"
    When I click the enable button for user "e2e-disabled@test.com"
    Then the user "e2e-disabled@test.com" should have status "Active"

  @p1
  Scenario: Filter users by role
    Given there are users with different roles
    When I filter users by role "Pro"
    Then I should only see users with role "Pro"

  @p1
  Scenario: Filter users by status
    Given there are users with different statuses
    When I filter users by status "Disabled"
    Then I should only see users with status "Disabled"

  @p2
  Scenario: Sort users by registration date
    When I sort users by "Registration Date" in "Descending" order
    Then the users should be sorted by registration date descending

  @p2
  Scenario: Sort users by email
    When I sort users by "Email" in "Ascending" order
    Then the users should be sorted alphabetically by email

  @p2
  Scenario: View user activity history
    Given there is a user with email "e2e-user@test.com"
    When I click on the user "e2e-user@test.com"
    And I click the activity history tab
    Then I should see the user's login history
    And I should see timestamps for each activity

  @p2
  Scenario: View user's saved boats
    Given there is a user with email "e2e-user@test.com" who has saved boats
    When I click on the user "e2e-user@test.com"
    And I click the saved boats tab
    Then I should see a list of the user's saved boats

  @p2
  Scenario: View user's price alerts
    Given there is a user with email "e2e-user@test.com" who has price alerts
    When I click on the user "e2e-user@test.com"
    And I click the price alerts tab
    Then I should see a list of the user's price alerts

  @p2
  Scenario: Paginate through user list
    Given there are more than 25 users
    When I navigate to page 2 of the user list
    Then I should see a different set of users
    And the pagination should show page 2 as active

  @p2
  Scenario: Export user list
    When I click the export users button
    Then a user list file should be downloaded
    And the file should contain user data

  @p2 @reset
  Scenario: Bulk disable users
    Given I have selected multiple active users
    When I click the bulk actions button
    And I select "Disable" from bulk actions
    And I confirm the bulk action
    Then the selected users should be disabled
    And I should see a success notification indicating the number of users disabled

  @p2
  Scenario: Cannot disable own admin account
    Given my admin email is "e2e-admin@test.com"
    Then the disable button for the admin user should be absent
