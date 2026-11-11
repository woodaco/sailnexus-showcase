@e2e @admin @intelligence @clusters
Feature: Admin — Clusters
  As an administrator
  I want to browse and operate on market-segment clusters
  So that I can keep segmentation accurate and surface issues quickly

  Background:
    Given I am logged in as an admin

  @smoke @p0
  Scenario: Overview renders the active analysis snapshot
    When I navigate to "/admin/clusters"
    Then I should see the cluster overview cards
    And the cluster overview should report at least 1 cluster
    And I should see the cluster recluster form

  @smoke @p0
  Scenario: Browse lists every cluster in the active analysis
    When I navigate to "/admin/clusters/browse"
    Then I should see the cluster browse grid
    And the cluster browse grid should have at least 1 cluster row

  @p0
  Scenario: Drill from browse into a cluster detail page
    When I navigate to "/admin/clusters/browse"
    And I click the first cluster row
    Then I should land on a cluster detail page
    And I should see the cluster detail header
    And I should see the cluster members table

  @p1
  Scenario: Relabel a cluster persists across reload
    When I navigate to "/admin/clusters/browse"
    And I click the first cluster row
    And I open the cluster relabel form
    And I set the cluster label to "E2E Relabeled Cluster"
    And I save the cluster relabel
    Then the cluster detail label should be "E2E Relabeled Cluster"
    When I reload the page
    Then the cluster detail label should be "E2E Relabeled Cluster"

  @p1
  Scenario: Mark a cluster member as an outlier
    When I navigate to "/admin/clusters/browse"
    And I click the first cluster row
    And I toggle the outlier flag on the first cluster member
    Then a toast about the outlier flag should appear

  @p2
  Scenario: Quality tab renders histograms for the active analysis
    When I navigate to "/admin/clusters/quality"
    Then I should see at least one cluster quality histogram

  @p2
  Scenario: Health tab reports embedding coverage and drift
    When I navigate to "/admin/clusters/health"
    Then I should see the cluster health cards

  @p2
  Scenario: Analyses page lists past runs and highlights the active one
    When I navigate to "/admin/clusters/analyses"
    Then I should see at least one analysis row
    And exactly one analysis row should be marked active

  @p2
  Scenario: Legacy market-map URL redirects to the clusters page
    When I navigate to "/admin/market-map"
    Then the URL should be "/admin/clusters"
