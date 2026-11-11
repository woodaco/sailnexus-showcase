@e2e @admin @identity @roles @p1
Feature: Admin — Roles & permissions
  As an administrator
  I want a catalog of roles and a reflection-derived permissions matrix
  So that I can audit which roles can hit which endpoints at a glance

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/roles"

  @smoke @p0
  Scenario: Page renders the role catalog and the permissions matrix
    Then I should see the roles heading
    And the role card for "Admin" should be visible
    And the role card for "SuperAdmin" should be visible
    And the role card for "Support" should be visible

  @p1
  Scenario: Filter narrows the matrix
    When I filter the permissions matrix by "Admin"
    Then the permissions matrix should show fewer rows than the total
