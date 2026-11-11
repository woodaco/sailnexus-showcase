@e2e @extraction-review @god-class-split @p1 @t-0688
Feature: ExtractionReview service family split out of the /Sub/ partial scheme
  As an integration of the moderation admin UI with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Extraction/ExtractionReviewService.cs +
    Services/Extraction/Sub/ExtractionReviewService.{Read,Stats,Approval,Bulk}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-service behind IExtractionReviewService into five narrow interfaces
  plus one shared listing-builder helper:
    IExtractionReviewReader        (GetPending / GetReviews / GetById / GetByCapture)
    IExtractionReviewWriter        (CreateReview / ShouldAutoApprove / ProcessAutoApproval)
    IExtractionReviewModerator     (Approve / Reject / EditFields)
    IExtractionReviewBulkModerator (BulkApprove / BulkReject)
    IExtractionReviewStatsService  (GetStats)
    IExtractionReviewListingBuilder (internal helper — shared by Moderator + BulkModerator)
  So that ExtractionReviewController (single flat controller, no partial) keeps
  hitting the same Python pipeline and DB shape behind the five narrow
  service dependencies that replaced the god IExtractionReviewService.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IExtractionReviewReader — pending list
  # GET /api/extraction-reviews/pending — formerly served by
  # Services/Extraction/Sub/ExtractionReviewService.Read.cs's
  # GetPendingReviewsAsync on the god IExtractionReviewService. Now served
  # by the narrow IExtractionReviewReader.GetPendingReviewsAsync.
  # Class-level [Authorize] + admin role; a 401 here would mean the auth
  # gate was lost, a 404 would mean the URL moved.
  # An empty PagedResult is a valid 200 — the e2e fixture is not required
  # to seed pending extraction reviews.
  # ===========================================

  @smoke @p1 @extraction-review @reader
  Scenario: Pending extraction-reviews endpoint still responds after the god-service split
    When I GET "/api/extraction-reviews/pending"
    Then the response status should be 200

  # ===========================================
  # IExtractionReviewReader — filtered list
  # GET /api/extraction-reviews — formerly Sub/Read.cs's
  # GetReviewsAsync(filter). Now IExtractionReviewReader.GetReviewsAsync.
  # The HasPromotedFixture/PromotedFixtureId batched hydration logic moved
  # with it; the URL shape is unchanged.
  # ===========================================

  @smoke @p1 @extraction-review @reader
  Scenario: Filtered extraction-reviews endpoint still responds after the god-service split
    When I GET "/api/extraction-reviews"
    Then the response status should be 200

  # ===========================================
  # IExtractionReviewStatsService — stats
  # GET /api/extraction-reviews/stats — formerly Sub/Stats.cs's
  # GetStatsAsync. Now IExtractionReviewStatsService.GetStatsAsync (the
  # only method on the narrow stats interface).
  # ===========================================

  @smoke @p1 @extraction-review @stats
  Scenario: Extraction-review stats endpoint still responds after the god-service split
    When I GET "/api/extraction-reviews/stats"
    Then the response status should be 200

  # ===========================================
  # IExtractionReviewReader — single review by id
  # GET /api/extraction-reviews/{id} — formerly Sub/Read.cs's
  # GetReviewByIdAsync. Now IExtractionReviewReader.GetReviewByIdAsync.
  # 404 with id=999999 is the correct shape — proves the route still
  # resolves and the narrow reader's null-return path still flows through
  # the ExtractionReviewManager (which adds DomReplayCapture hydration on
  # top — that hydration is unchanged).
  # ===========================================

  @smoke @p1 @extraction-review @reader
  Scenario: Single extraction-review-by-id endpoint still returns 404 for unknown ids after the split
    When I GET "/api/extraction-reviews/999999"
    Then the response status should be 404
