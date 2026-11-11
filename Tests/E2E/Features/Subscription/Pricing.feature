@e2e @subscription @pricing @p0
Feature: Subscription Pricing
  As a potential subscriber
  I want to view and compare subscription plans
  So that I can choose the best plan for my needs

  Background:
    Given I am on the pricing page

  @smoke @p0
  Scenario: View pricing page displays all subscription plans
    Then I should see the pricing page
    And I should see the "Free" plan
    And I should see the "Pro" plan
    And I should see the "Enterprise" plan

  @smoke @p0
  Scenario: View pricing details for Free plan
    When I view the "Free" plan card
    Then I should see the plan price "$0"
    And I should see the billing frequency "forever"
    And I should see feature "Browse ALL listings"
    And I should see feature "5 saved favorites"
    And I should see feature "3 price alerts"

  @smoke @p0
  Scenario: View pricing details for Pro plan
    When I view the "Pro" plan card
    Then I should see the plan price "$29"
    And I should see the billing frequency "per month"
    And I should see feature "AI-powered recommendations"
    And I should see feature "Market intelligence"
    And I should see feature "Price predictions"
    And I should see feature "SMS notifications"
    And I should see feature "Unlimited alerts"

  @p0
  Scenario: View pricing details for Enterprise plan
    When I view the "Enterprise" plan card
    Then I should see the plan price "$99"
    And I should see the billing frequency "per month"
    And I should see feature "Everything in Pro"
    And I should see feature "API access"
    And I should see feature "Custom scrapers"
    And I should see feature "Bulk export"
    And I should see feature "Priority support"

  @smoke @p0
  Scenario: Toggle between monthly and annual billing
    Given the billing toggle is set to "monthly"
    When I toggle to annual billing
    Then the billing toggle should show "annual"
    And I should see the annual discount badge
    And the "Pro" plan should show the annual price "$290"
    And the "Enterprise" plan should show the annual price "$990"

  @p0
  Scenario: Toggle back to monthly billing
    Given the billing toggle is set to "annual"
    When I toggle to monthly billing
    Then the billing toggle should show "monthly"
    And the "Pro" plan should show the monthly price "$29"
    And the "Enterprise" plan should show the monthly price "$99"

  @p0
  Scenario: Annual billing shows savings percentage
    When I toggle to annual billing
    Then the "Pro" plan should display "Save 17%" badge
    And the "Enterprise" plan should display "Save 17%" badge

  @p1
  Scenario: Compare plan features in feature comparison table
    When I click on "Compare all features"
    Then I should see the feature comparison table
    And the table should have columns for "Free", "Pro", and "Enterprise"
    And I should see feature row "Saved favorites" with values "5", "Unlimited", "Unlimited"
    And I should see feature row "Price alerts" with values "3", "Unlimited", "Unlimited"
    And I should see feature row "AI recommendations" with values "No", "Yes", "Yes"
    And I should see feature row "API access" with values "No", "No", "Yes"

  @p1
  Scenario: Feature comparison table shows checkmarks and x marks
    When I click on "Compare all features"
    Then features available in a plan should show a checkmark
    And features not available should show an x mark

  @p1
  Scenario: Highlight recommended plan
    Then the "Pro" plan should be highlighted as "Most Popular"
    And the "Pro" plan card should have a special border or badge

  @smoke @p0
  Scenario: Select Free plan navigates to registration
    Given I am not logged in
    When I click "Get Started" on the "Free" plan
    Then I should be redirected to the registration page
    And the selected plan "free" should be preserved in the URL

  @smoke @p0
  Scenario: Select Pro plan navigates to checkout
    Given I am logged in as a basic user
    When I click "Subscribe" on the "Pro" plan
    Then I should be redirected to the checkout page
    And the checkout should show the "Pro" plan selected
    And the checkout should show the price "$29"

  @p0
  Scenario: Select Enterprise plan navigates to checkout
    Given I am logged in as a user
    When I click "Subscribe" on the "Enterprise" plan
    Then I should be redirected to the checkout page
    And the checkout should show the "Enterprise" plan selected

  @p1
  Scenario: Select plan with annual billing selected
    Given I am logged in as a basic user
    And the billing toggle is set to "annual"
    When I click "Subscribe" on the "Pro" plan
    Then I should be redirected to the checkout page
    And the checkout should show annual billing selected
    And the checkout should show the annual price "$290"

  @p1
  Scenario: Plan selection preserves billing preference
    Given I am logged in as a basic user
    And I toggle to annual billing
    When I click "Subscribe" on the "Pro" plan
    Then the checkout page should retain the annual billing selection

  @p2
  Scenario: Mobile responsive pricing cards stack vertically
    Given the viewport is mobile size
    Then the pricing cards should be displayed in a single column
    And all plan information should be visible

  @p2
  Scenario: FAQ section is displayed on pricing page
    Then I should see the FAQ section
    And I should see at least 5 frequently asked questions

  @p2
  Scenario: Expand and collapse FAQ items
    When I click on the first FAQ question
    Then the answer should be visible
    When I click on the first FAQ question again
    Then the answer should be hidden

  @p1
  Scenario: Contact sales link for Enterprise plan
    When I view the "Enterprise" plan card
    Then I should see a "Contact Sales" option
    When I click "Contact Sales"
    Then I should see the contact sales form or modal

  @p1
  Scenario: Current plan indicator for logged in user
    Given I am logged in as a "Pro" subscriber
    When I am on the pricing page
    Then the "Pro" plan should show "Current Plan" indicator
    And the "Pro" plan button should say "Manage Subscription"

  @p1
  Scenario: Upgrade option shown for lower tier subscribers
    Given I am logged in as a "Free" subscriber
    When I am on the pricing page
    Then the "Pro" plan button should say "Upgrade"
    And the "Enterprise" plan button should say "Upgrade"

  @p2
  Scenario: Money back guarantee badge is displayed
    Then I should see a "30-day money-back guarantee" badge

  @p2
  Scenario: Plan benefits tooltip provides additional details
    When I hover over the info icon for "Price predictions"
    Then I should see a tooltip with feature description
