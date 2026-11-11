@e2e @admin @users @controller-split @p1 @t-0687
Feature: Users family controllers split out of the /Sub/ partial scheme
  As an integration of the admin user-management SPA with the .NET backend
  I want every endpoint that used to live in
    Controllers/Users/Sub/UserController.*.cs
    (Crud, Mfa, RolesAndLock, Bulk, Impersonation, HistoryAndAlerts, Activity)
  to keep serving its original URL after the T-0687 refactor split the
  partial class into per-resource controllers
  So that the admin SPA contract is unchanged even though the controller
    boundaries moved.

  # The seven new controllers each own a slice of the /api/user/* surface:
  #   UserController                 - core CRUD     (GET / POST / PUT / DELETE)
  #   UserMfaController              - /{id}/2fa/*
  #   UserRolesController            - /roles, /{id}/roles, /{id}/reset-password,
  #                                    /{id}/send-password-reset, /{id}/lock,
  #                                    /{id}/unlock
  #   UserBulkController             - /bulk/delete
  #   UserImpersonationController    - /{id}/impersonate, /impersonate/stop
  #   UserHistoryAndAlertsController - /{id}/login-history, /{id}/alerts
  #   UserActivityController         - /paginated, /{id}/activity, /{id}/favorites
  #
  # Each scenario below drives one URL from one of those controllers via the
  # real SPA so a wiring/route-collision regression after the split would fail
  # the corresponding admin UI flow.

  Background:
    Given I am logged in as an admin
    And I am on the user management page

  # ===========================================
  # UserActivityController — GET /api/user/paginated
  # The admin grid is hydrated by /api/user/paginated. If the new
  # controller had a wiring bug the table would render "0 users".
  # ===========================================

  @smoke @p1
  Scenario: User list hydrates after the Users partial split
    Then I should see the users list
    And I should see at least one user

  # ===========================================
  # UserController — GET /api/user/{id}
  # The user-details panel calls /api/user/{id} when an admin clicks a row.
  # ===========================================

  @p1
  Scenario: User details panel still loads after the split
    Given there is a user with email "e2e-user@test.com"
    When I click on the user "e2e-user@test.com"
    Then I should see the user details panel
    And I should see the user's email

  # ===========================================
  # UserRolesController — POST /api/user/{id}/roles
  # The role-editor calls /api/user/{id}/roles to persist a role change.
  # ===========================================

  @p1
  Scenario: Role edit still persists after the split
    Given there is a standard user with email "e2e-basic@test.com"
    When I click on the user "e2e-basic@test.com"
    And I click the edit role button
    And I select role "Pro"
    And I click save changes
    Then the user "e2e-basic@test.com" should have role "Pro"

  # ===========================================
  # UserHistoryAndAlertsController — GET /api/user/{userId}/login-history
  # The login-history tab calls /api/user/{userId}/login-history.
  # ===========================================

  @p1
  Scenario: Login history still loads after the split
    Given there is a user with email "e2e-user@test.com"
    When I click on the user "e2e-user@test.com"
    And I click the activity history tab
    Then I should see the user's login history

  # ===========================================
  # UserHistoryAndAlertsController — GET /api/user/{id}/alerts
  # The price-alerts tab calls /api/user/{id}/alerts.
  # ===========================================

  @p1
  Scenario: User alerts tab still loads after the split
    Given there is a user with email "e2e-user@test.com" who has price alerts
    When I click on the user "e2e-user@test.com"
    And I click the price alerts tab
    Then I should see a list of the user's price alerts
