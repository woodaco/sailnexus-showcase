@e2e @admin @infra @containers @p1
Feature: Admin — Containers
  As an administrator
  I want to see every stack container and its state
  So that I can spot dead services and restart them without dropping to docker CLI

  Background:
    Given I am logged in as an admin
    When I navigate to "/admin/infra/containers"

  @smoke @p0
  Scenario: Page lists at least one container from the dev stack
    Then I should see the containers heading
    And the containers list should show at least one row
