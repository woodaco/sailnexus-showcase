@e2e @user @clustering @discovery @p1
Feature: Cluster discovery for end users
  As a logged-in user
  I want to see market segments and find similar boats
  So that I can discover boats that fit my interests beyond keyword search

  Background:
    Given I am logged in as a user with an active AI subscription
    And the database has seed listings clustered into segments

  @smoke @p1
  Scenario: Segments endpoint returns the active analysis's clusters
    When I GET "/api/clusters/segments?pageSize=50"
    Then the response status should be 200
    And the response should be a JSON array
    And every item should have keys "key", "label", "size", "coherenceScore"
    And the array should contain at least 2 non-outlier segments

  @p1
  Scenario: Listings endpoint returns members of a known segment
    Given a clustered boat with ID 1
    When I GET "/api/clusters/segments?pageSize=1" and capture the first segment key as "segmentKey"
    And I GET "/api/clusters/{segmentKey}/listings?pageSize=5"
    Then the response status should be 200
    And the response should be a JSON array
    And every item should have keys "id", "title", "similarityScore"

  @p1
  Scenario: Insights endpoint returns momentum + top deals for a known segment
    When I GET "/api/clusters/segments?pageSize=1" and capture the first segment key as "segmentKey"
    And I GET "/api/clusters/{segmentKey}/insights"
    Then the response status should be 200
    And the response body should have key "clusterKey" equal to "{segmentKey}"
    And the response body should have key "topDeals" of type array

  @p1
  Scenario: Similar-boats endpoint returns the right shape
    Given a clustered boat with ID 1
    When I GET "/api/clusters/similar/1?limit=6"
    Then the response status should be 200
    And the response should be a JSON array
    And the array should not contain an item with id 1
    And every item should have keys "id", "title", "similarityScore"

  @p1
  Scenario: Similar-boats endpoint 404s for an uncategorized boat
    Given an active boat with ID 999999 that is NOT in any cluster
    When I GET "/api/clusters/similar/999999"
    Then the response status should be 404

  @p1 @ui
  Scenario: Boat detail page renders the Similar boats panel for a clustered boat
    Given a clustered boat with ID 1
    When I navigate to "/app/boats/1"
    Then the "similar-boats-panel" testid should be visible
    And the panel should list at least 1 "similar-boat-card"

  @p1 @ui
  Scenario: Boat detail page hides the panel for an uncategorized boat
    Given an active boat with ID 999999 that is NOT in any cluster
    When I navigate to "/app/boats/999999"
    Then the "similar-boats-panel" testid should NOT be visible
