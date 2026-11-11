@e2e @admin @scrapers @p1
Feature: Scraper Management
  As an administrator of SailNexus
  I want to manage web scrapers
  So that I can control data collection and monitor scraping operations

  Background:
    Given I am logged in as an admin
    And I am on the scrapers management page

  @smoke @p0
  Scenario: View scraper list
    Then I should see the scrapers list
    And I should see at least one scraper configured
    And each scraper should display its name and status

  @p0
  Scenario: View scraper status details
    Given there is an active scraper "SailboatData Scraper"
    When I click on the scraper "SailboatData Scraper"
    Then I should see the scraper details panel
    And I should see the scraper status
    And I should see the last run time
    And I should see the total listings scraped count

  @p1 @reset @flaky
  Scenario: Start a stopped scraper
    Given there is a stopped scraper "Test Marketplace Scraper"
    When I click the start button for "Test Marketplace Scraper"
    Then the scraper "Test Marketplace Scraper" should show status "Running"
    And I should see a success notification "Scraper started successfully"

  @p1 @reset @flaky
  Scenario: Stop a running scraper
    Given there is a running scraper "Active Scraper"
    When I click the stop button for "Active Scraper"
    Then the scraper "Active Scraper" should show status "Idle"
    And I should see a success notification "Scraper stopped successfully"

  @p1
  Scenario: View scraper logs
    Given there is a scraper "SailboatData Scraper" with recent activity
    When I click on the scraper "SailboatData Scraper"
    And I click the view logs button
    Then I should see the scraper logs panel
    And I should see log entries with timestamps
    And I should see log entries with severity levels

  @p1
  Scenario: Filter scraper logs by severity
    Given I am viewing logs for scraper "SailboatData Scraper"
    When I select log level filter "Error"
    Then I should only see log entries with severity "Error"

  @p1
  Scenario: Configure scraper settings
    Given there is a scraper "Test Marketplace Scraper"
    When I click the configure button for "Test Marketplace Scraper"
    Then I should see the scraper configuration form
    And I should see the scraping interval setting
    And I should see the concurrent requests setting
    And I should see the rate limit setting

  @p1 @reset
  Scenario: Update scraper configuration
    Given I am configuring scraper "Test Marketplace Scraper"
    When I set the scraping interval to "60" minutes
    And I set the concurrent requests to "5"
    And I click save configuration
    Then I should see a success notification "Scraper updated successfully"
    And the scraper configuration should be updated

  @p1
  Scenario: Real-time status updates via SignalR
    Given there is a running scraper "Active Scraper"
    When the scraper processes a new listing
    Then I should see the listings count update in real-time
    And I should see the last activity timestamp update

  @p2
  Scenario: View scraper run history
    Given there is a scraper "SailboatData Scraper" with run history
    When I click on the scraper "SailboatData Scraper"
    And I click the run history tab
    Then I should see a list of previous scraper runs
    And each run should show start time, end time, and status
    And each run should show the number of listings processed

  @p2 @reset
  Scenario: Manually trigger scraper run
    Given there is a configured scraper "Test Marketplace Scraper"
    When I click the run now button for "Test Marketplace Scraper"
    Then the scraper "Test Marketplace Scraper" should show status "Running"
    And I should see a success notification "Scraper started successfully"

  @p2
  Scenario: View scraper error details
    Given there is a scraper "Failing Scraper" with errors
    When I click on the scraper "Failing Scraper"
    And I click the errors tab
    Then I should see a list of recent errors
    And each error should show the error message
    And each error should show the timestamp
    And each error should show the URL that failed

  @p2 @reset
  Scenario: Pause all scrapers
    Given there are multiple running scrapers
    When I click the pause all scrapers button
    Then all scrapers should show status "Paused"
    And I should see a bulk operation notification

  @p2 @reset
  Scenario: Resume all scrapers
    Given there are multiple paused scrapers
    When I click the resume all scrapers button
    Then all scrapers should show status "Running"
    And I should see a bulk operation notification

  @p2
  Scenario: Scraper health indicator
    Given there are scrapers with various health states
    Then I should see health indicators for each scraper
    And healthy scrapers should show a green indicator
    And unhealthy scrapers should show a red indicator
    And warning state scrapers should show a yellow indicator

  @p2
  Scenario: Export scraper logs
    Given I am viewing logs for scraper "SailboatData Scraper"
    When I click the export logs button
    Then a log file should be downloaded
    And the file should contain the visible log entries

  @p1 @scrape-flow @reset
  Scenario: Admin triggers a scraper and monitors progress
    Given there is a configured scraper "Test Marketplace Scraper"
    And I have a SignalR connection to the scraper hub
    When I navigate to the scrapers management page
    And I click the run now button for "Test Marketplace Scraper"
    Then the scraper "Test Marketplace Scraper" should show status "Running"
    And I should see a success notification "Scraper started successfully"
    When the scraper run completes via the API
    Then the scraper run should be recorded in the database as "Completed"
    And the run history should show the new completed run for "Test Marketplace Scraper"
    And the scraper run should have processed items
