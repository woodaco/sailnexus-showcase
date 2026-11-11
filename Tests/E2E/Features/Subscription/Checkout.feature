@e2e @subscription @checkout @p0
Feature: Subscription Checkout
  As a user subscribing to a plan
  I want to be redirected to secure payment processing
  So that I can upgrade my subscription

  # The inline payment form was removed in favor of Stripe Checkout (hosted
  # session). In E2E tests Stripe is not configured (VITE_STRIPE_PUBLISHABLE_KEY
  # is absent), so the /checkout page renders a local order summary previewing
  # the selected plan and price along with a Back to Pricing button. With
  # Stripe configured in real production, authenticated users redirect to
  # Stripe's hosted checkout instead. These scenarios exercise routing guards,
  # plan lookup, and the local-summary UI shown without Stripe.

  Background:
    Given I am logged in as a user

  @smoke @p0
  Scenario: Free plan bypasses checkout and goes straight to app
    When I am on the checkout page with the "Free" plan selected
    Then I should be redirected to the app dashboard

  @smoke @p0
  Scenario: Missing plan parameter redirects to pricing
    When I navigate to the checkout page without a plan
    Then I should be redirected to the pricing page

  @smoke @p0
  Scenario: Checkout page renders with a valid paid plan selected
    When I am on the checkout page with the "Pro" plan selected
    Then the checkout page container should be visible

  @p0
  Scenario: Checkout shows local order summary when Stripe is not configured
    Given I am on the checkout page with the "Pro" plan selected
    Then I should see the order summary
    And I should see a back to pricing button

  @p1
  Scenario: Back to pricing button from local order summary
    Given I am on the checkout page with the "Pro" plan selected
    When I click the back to pricing button
    Then I should be redirected to the pricing page
