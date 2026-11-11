@e2e @journey @realtime @p2
Feature: Journey Timeline and Voyage Dashboard
  As a SailNexus user
  I want to see my voyage timeline with animated globe and real-time milestones
  So that I can track my boat-hunting journey

  Background:
    Given I am logged in as "e2e-user@test.com"
    And the SignalR hubs are available
    And I have seeded the following journey events:
      | event_type | boat_id | timestamp_offset |
      | favorite   | 1       | -30 days         |
      | view       | 1       | -25 days         |
      | inquiry    | 1       | -20 days         |
      | showing    | 1       | -15 days         |
      | survey     | 1       | -10 days         |
      | financing  | 1       | -5 days          |

  # =============================================================================
  # Voyage Globe and Navigation
  # =============================================================================

  @smoke @p2
  Scenario: Voyage globe renders with correct port sequence
    When I navigate to the voyage dashboard
    Then the voyage globe should be visible
    And the animated sailboat should render on the globe
    And the port markers should appear in chronological order
    And the boat path should follow from earliest to latest event

  @p2
  Scenario: Time scrubber autoplay animates smoothly without dropped frames
    When I navigate to the voyage dashboard
    And I start the time scrubber autoplay
    Then the sailboat animation should move continuously
    And the animation framerate should maintain 30+ fps
    And the animation should not freeze or stutter

  @p2
  Scenario: Time scrubber allows manual seeking through timeline
    When I navigate to the voyage dashboard
    And I drag the time scrubber to 50% position
    Then the sailboat should move to the corresponding position
    And the date display should update to show the correct time

  # =============================================================================
  # Stage Tracker
  # =============================================================================

  @p2
  Scenario: Stage tracker advances as expected from JourneyStageCalculator rules
    When I navigate to the voyage dashboard
    Then the stage tracker should display the current stage
    And the stage should advance based on the number of events
    And completed stages should show checkmark indicators

  @p2
  Scenario: Stage tracker shows progress between stages
    When I navigate to the voyage dashboard
    Then the stage progress bar should reflect completion percentage
    And the upcoming stage should be highlighted

  # =============================================================================
  # Milestones and Real-Time Updates
  # =============================================================================

  @p2
  Scenario: Milestones unlock and toast in real-time via SignalR
    When I navigate to the voyage dashboard
    And I connect to the NotificationHub
    Then I should see milestone cards for unlocked achievements
    And when a new event generates a milestone
    Then I should receive a toast notification in real-time
    And the milestone card should animate into the commendations panel

  @p2
  Scenario: Milestone cards display correctly with icon and description
    When I navigate to the voyage dashboard
    Then each milestone card should show:
      | field      |
      | icon       |
      | title      |
      | description|
      | timestamp  |

  # =============================================================================
  # Logbook Tab
  # =============================================================================

  @p2
  Scenario: Logbook tab renders without errors
    When I navigate to the voyage dashboard
    And I click on the "Logbook" tab
    Then the logbook view should load successfully
    And the list of journey events should display chronologically
    And each event should show date, type, and details

  @p2
  Scenario: Logbook displays all event types correctly
    When I navigate to the voyage dashboard
    And I click on the "Logbook" tab
    Then I should see events of type:
      | type      |
      | favorite  |
      | view      |
      | inquiry   |
      | showing   |
      | survey    |
      | financing |

  # =============================================================================
  # Port Log Tab
  # =============================================================================

  @p2
  Scenario: Port Log tab renders without errors and groups events by boat
    When I navigate to the voyage dashboard
    And I click on the "Port Log" tab
    Then the port log view should load successfully
    And events should be grouped by boat listing
    And each boat section should show all related events

  # =============================================================================
  # Insights Tab
  # =============================================================================

  @p2
  Scenario: Insights tab renders without errors
    When I navigate to the voyage dashboard
    And I click on the "Insights" tab
    Then the insights view should load successfully
    And analytics summary should display:
      | metric              |
      | total events count  |
      | average days between|
      | most active period  |

  # =============================================================================
  # Threads Tab
  # =============================================================================

  @p2
  Scenario: Threads tab renders without errors and shows boat threads
    When I navigate to the voyage dashboard
    And I click on the "Threads" tab
    Then the threads view should load successfully
    And each boat should have a conversation thread
    And threads should display related journey events

  # =============================================================================
  # Boat-Specific Deep Link
  # =============================================================================

  @p2
  Scenario: Boat-specific deep-link returns scoped feed for single boat
    When I navigate to the boat journey deep-link for boat 1
    Then the feed should only show events related to boat 1
    And the timeline should be filtered to that boat's journey
    And the globe should focus on that boat's port sequence

  @p2
  Scenario: Boat feed maintains correct event count and types
    When I navigate to the boat journey deep-link for boat 1
    Then the feed should contain exactly 6 events
    And the events should match the seeded events for boat 1
    And the event types should be in correct order
