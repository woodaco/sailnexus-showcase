@e2e @admin @monitoring @p1
Feature: System Monitoring
  As an administrator of SailNexus
  I want to monitor system health and performance
  So that I can ensure the platform is running smoothly

  Background:
    Given I am logged in as an admin
    And I am on the monitoring dashboard

  @smoke @p0
  Scenario: View system health overview
    Then I should see the system health dashboard
    And I should see the overall system status indicator
    And I should see the API health status
    And I should see the database health status
    And I should see the scraper service health status

  @p0
  Scenario: View metrics dashboard
    When I click on the metrics tab
    Then I should see the metrics dashboard
    And I should see the active users count
    And I should see the total listings count
    And I should see the requests per minute metric
    And I should see the average response time metric

  @p1
  Scenario: View error logs
    When I click on the error logs tab
    Then I should see the error logs panel
    And I should see recent error entries
    And each error should display timestamp, message, and source

  @p1
  Scenario: Filter error logs by date range
    Given I am viewing error logs
    When I set the date range from "2024-01-01" to "2024-01-31"
    And I click apply filter
    Then I should only see errors within the specified date range

  @p1
  Scenario: Filter error logs by source
    Given I am viewing error logs
    When I filter by source "ScraperService"
    Then I should only see errors from "ScraperService"

  @p1
  Scenario: View active sessions
    When I click on the active sessions tab
    Then I should see the active sessions panel
    And I should see a list of currently logged in users
    And each session should display user email and login time
    And each session should display session duration

  @p1
  Scenario: View session details
    Given there are active user sessions
    When I click on a session for user "activeuser@example.com"
    Then I should see the session details
    And I should see the user's IP address
    And I should see the user's browser information
    And I should see the session start time

  @p1
  Scenario: Real-time metrics updates
    Given I am on the metrics dashboard
    When new requests are processed
    Then I should see the requests per minute update in real-time
    And I should see the active users count update

  @p2
  Scenario: View CPU and memory usage
    When I click on the system resources tab
    Then I should see the CPU usage chart
    And I should see the memory usage chart
    And the charts should show historical data

  @p2
  Scenario: View database performance metrics
    When I click on the database tab
    Then I should see database query statistics
    And I should see the average query time
    And I should see the active connections count
    And I should see slow query alerts if any

  @p2
  Scenario: View API endpoint performance
    When I click on the API performance tab
    Then I should see a list of API endpoints
    And each endpoint should show average response time
    And each endpoint should show request count
    And each endpoint should show error rate

  @p2
  Scenario: Configure alert thresholds
    When I click the alert settings button
    Then I should see the alert configuration panel
    When I set the error rate threshold to "5" percent
    And I set the response time threshold to "2000" milliseconds
    And I click save alert settings
    Then the monitoring dashboard should remain functional

  @p2
  Scenario: View triggered alerts
    When I click on the alerts tab
    Then I should see a list of triggered alerts
    And each alert should show the metric that triggered it
    And each alert should show the threshold that was exceeded
    And each alert should show the timestamp

  @p2
  Scenario: Acknowledge alert
    Given there is an unacknowledged alert
    When I click the acknowledge button for the alert
    Then the alert should be marked as acknowledged
    And the monitoring dashboard should remain functional

  @p2
  Scenario: View scraper performance metrics
    When I click on the scraper metrics tab
    Then I should see scraper performance charts
    And I should see listings scraped over time
    And I should see scraper error rates
    And I should see average scrape duration

  @p2
  Scenario: Export monitoring data
    When I click the export monitoring data button
    And I select date range "Last 7 days"
    And I select metrics to export
    And I click export
    Then a monitoring data file should be downloaded

  @p2
  Scenario: View SignalR connection statistics
    When I click on the real-time connections tab
    Then I should see SignalR hub statistics
    And I should see the number of active connections
    And I should see connection distribution by hub
    And I should see message throughput

  @p2
  Scenario: System health degraded indicator
    Given the database response time is above threshold
    Then the system health status should be displayed
    And the health indicator should reflect the current status
    And I should see a warning message about database performance

  @p2
  Scenario: System health critical indicator
    Given the API service is unavailable
    Then the system health status should be displayed
    And the health indicator should reflect the current status
    And I should see an error message about API availability

  @p2
  Scenario: Refresh monitoring data
    When I click the refresh button
    Then all monitoring data should be refreshed
    And I should see updated timestamps on all metrics
