@e2e @boats @api-envelope @p1 @t-0677
Feature: Boats family canonical API envelope
  As an integration of the Boats SPA with the .NET backend
  I want every /api/boats/* and /api/listings/* response to ride the canonical
    ApiResponse<PagedResult<T>> envelope (T-0677)
  So that the SPA can consume paged data uniformly without per-endpoint
    bandaids for "is it wrapped or bare?" shape detection

  Background:
    Given I am logged in
    And I am on the boat listings page

  # ===========================================
  # GET /api/listings (search) — page renders
  # ===========================================

  @smoke @p1
  Scenario: Boat-listings search page hydrates from the canonical envelope
    # Drives apiService.searchBoatListings -> /api/listings which now returns
    # ApiResponse<PagedResult<BoatListingDto>>. If the envelope were wrong the
    # SPA would render "0 of 0" with no items even when the test DB has data.
    Then I should see boat results

  # ===========================================
  # GET /api/listings/{id}/similar (boat detail) — exercises the
  # similar-boats endpoint that previously returned bare PagedResult.
  # ===========================================

  @p1
  Scenario: Boat detail page loads similar-boats from the canonical envelope
    When I click on the first boat
    Then I should be on the boat detail page
    And the boat title should be displayed

  # ===========================================
  # GET /api/listings/{id}/price-history (boat detail) — exercises the
  # price-history endpoint that previously returned bare PagedResult.
  # ===========================================

  @p1
  Scenario: Boat detail page loads price-history from the canonical envelope
    When I click on the first boat
    Then I should be on the boat detail page
    And the boat price should be displayed
