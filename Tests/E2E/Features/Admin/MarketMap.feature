@e2e @admin @intelligence @market-map @p2
Feature: Admin — Market Map redirect
  The legacy /admin/market-map URL was retired in the clustering refactor;
  it now redirects to /admin/clusters. This feature pins the redirect so
  inbound bookmarks keep working until the route is removed entirely.

  Background:
    Given I am logged in as an admin

  Scenario: Legacy market-map URL redirects to /admin/clusters
    When I navigate to "/admin/market-map"
    Then the URL should be "/admin/clusters"
