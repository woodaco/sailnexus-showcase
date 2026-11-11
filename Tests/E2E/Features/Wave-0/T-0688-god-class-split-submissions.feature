@e2e @submissions @god-class-split @p1 @t-0688
Feature: UserSubmissionService family split out of the /Submissions/ partial scheme
  As an integration of the user-submission moderation UI and the public
  boat-listing wizard with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Users/UserSubmissionService.cs +
    Services/Users/Submissions/UserSubmissionService.{AdminReview,
      ListingHelpers,Listings,Mappers,Models,Quality,Suggestions,
      Validation}.cs
  to keep serving its original URL after the T-0688 Wave D refactor
  split the one god-service behind IUserSubmissionService (24 methods
  spanning listings + boat models + matcher + admin moderation +
  cross-cutting summary + quality scoring) into four narrow interfaces:
    IUserListingSubmissionService    (SubmitListing / UpdateUserListing /
                                       DeleteUserListing / GetUserListings /
                                       GetUserListingById /
                                       UploadListingImages /
                                       DeleteListingImage /
                                       SetPrimaryImage — 8 methods)
    IUserBoatModelSubmissionService  (GetBoatModelSuggestions /
                                       AnalyzeBoatMatch / SubmitBoatModel /
                                       GetUserBoatModels /
                                       GetUserBoatModelById /
                                       UpdateUserBoatModel /
                                       DeleteUserBoatModel /
                                       UploadBoatModelImages — 8 methods)
    IUserSubmissionModerationService (GetPendingSubmissions /
                                       ApproveSubmission /
                                       RejectSubmission — 3 methods;
                                       drives both the single + bulk
                                       moderation HTTP surfaces)
    IUserSubmissionSummaryService    (GetUserSubmissionSummary — 1 method;
                                       cross-cuts listings + boat models so
                                       it stays distinct from the per-domain
                                       services)
  + internal static UserSubmissionMappers / UserSubmissionValidation /
    UserSubmissionQuality / UserSubmissionListingHelpers (shared
    pure-function helpers, NOT interfaces — same Wave A/B/C convention
    that kept Mappers + Validation + Quality off the DI surface).
  So that each of the four T-0687-split UserSubmissions controllers
  (UserSubmissionsController, UserBoatModelSubmissionsController,
  UserSubmissionsModerationController, UserSubmissionsCaptureController)
  can take only the narrow services it actually exercises:
    UserSubmissionsController             → IUserListingSubmissionService +
                                              IUserSubmissionSummaryService
    UserBoatModelSubmissionsController    → IUserBoatModelSubmissionService
    UserSubmissionsModerationController   → IUserSubmissionModerationService
    UserSubmissionsCaptureController      → (none — DOM-capture-only,
                                              never used IUserSubmissionService)

  Background:
    Given the backend is up

  # ===========================================
  # DI smoke: backend boots after the split
  # All four AddScoped registrations replaced the single
  # AddScoped<IUserSubmissionService> in
  # Extensions/ServiceCollectionExtensions.cs. A missing registration or
  # a stale namespace reference would surface as an unresolved-dependency
  # failure at startup that the healthcheck below would expose. The four
  # T-0687 controllers under Controllers/Users/ all resolve their narrow
  # services through the container; if any of the four registrations was
  # missing the controllers would 500 on first request.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the user-submission service split
    When I GET the backend health endpoint
    Then I receive a 200 OK response

  # ===========================================
  # IUserBoatModelSubmissionService — boat-model matcher
  # POST /api/submissions/boats/match — formerly served by
  # Services/Users/Submissions/UserSubmissionService.Suggestions.cs's
  # GetBoatModelSuggestionsAsync on the god IUserSubmissionService. Now
  # served by IUserBoatModelSubmissionService.GetBoatModelSuggestionsAsync
  # through UserBoatModelSubmissionsController.GetBoatModelSuggestions.
  # [AllowAnonymous] on the action so the SPA's listing-submit wizard can
  # show suggestions before the user signs in — preserved byte-for-byte.
  # An empty suggestions list is a valid 200 response when no boats in
  # the e2e fixture happen to match the make/model query.
  # ===========================================

  @p1 @submissions @boat-models
  Scenario: Boat-model matcher endpoint still responds after the god-service split
    When I POST to "/api/submissions/boats/match" with body:
      """
      { "make": "Catalina", "model": "30", "maxSuggestions": 5 }
      """
    Then the response status should be 200

  # ===========================================
  # IUserListingSubmissionService — list my listings
  # GET /api/submissions/listings/mine — formerly served by
  # Services/Users/Submissions/UserSubmissionService.Listings.cs's
  # GetUserListingsAsync on the god IUserSubmissionService. Now served
  # by IUserListingSubmissionService.GetUserListingsAsync through
  # UserSubmissionsController.GetMyListings. Class-level [Authorize] —
  # a 401 here would mean the auth gate moved between the listing
  # service and the controller; a 404 would mean the URL moved.
  # Empty PagedResult is a valid 200.
  # ===========================================

  @p1 @submissions @listings
  Scenario: My-listings endpoint still responds after the god-service split
    Given I am logged in as a normal user
    When I GET "/api/submissions/listings/mine"
    Then the response status should be 200

  # ===========================================
  # IUserBoatModelSubmissionService — list my boat models
  # GET /api/submissions/boats/mine — formerly served by
  # Services/Users/Submissions/UserSubmissionService.Models.cs's
  # GetUserBoatModelsAsync on the god IUserSubmissionService. Now served
  # by IUserBoatModelSubmissionService.GetUserBoatModelsAsync through
  # UserBoatModelSubmissionsController.GetMyBoatModels. Class-level
  # [Authorize]. Empty PagedResult is a valid 200.
  # ===========================================

  @p1 @submissions @boat-models
  Scenario: My-boat-models endpoint still responds after the god-service split
    Given I am logged in as a normal user
    When I GET "/api/submissions/boats/mine"
    Then the response status should be 200

  # ===========================================
  # IUserSubmissionSummaryService — cross-cutting summary
  # GET /api/submissions/summary — formerly served by
  # Services/Users/Submissions/UserSubmissionService.Quality.cs's
  # GetUserSubmissionSummaryAsync on the god IUserSubmissionService. Now
  # served by IUserSubmissionSummaryService.GetUserSubmissionSummaryAsync
  # through UserSubmissionsController.GetSubmissionSummary. Spans both
  # listings and boat models so it lives on its own narrow service
  # rather than on either per-domain service. Empty UserSubmissionSummaryDto
  # (all counts zero) is a valid 200.
  # ===========================================

  @p1 @submissions @summary
  Scenario: Submission-summary endpoint still responds after the god-service split
    Given I am logged in as a normal user
    When I GET "/api/submissions/summary"
    Then the response status should be 200

  # ===========================================
  # IUserSubmissionModerationService — pending queue
  # GET /api/submissions/admin/pending — formerly served by
  # Services/Users/Submissions/UserSubmissionService.AdminReview.cs's
  # GetPendingSubmissionsAsync on the god IUserSubmissionService. Now
  # served by IUserSubmissionModerationService.GetPendingSubmissionsAsync
  # through UserSubmissionsModerationController.GetPendingSubmissions.
  # Class-level [Authorize(Roles=Admin/SuperAdmin/Moderator)] — a 403
  # would mean the role gate moved; an empty queue is a valid 200 when
  # the e2e fixture has no pending submissions seeded.
  # ===========================================

  @p1 @submissions @moderation @admin
  Scenario: Admin pending-submissions endpoint still responds after the god-service split
    Given I am logged in as an admin
    When I GET "/api/submissions/admin/pending"
    Then the response status should be 200
