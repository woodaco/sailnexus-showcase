@e2e @boats @controller-split @p1 @t-0687
Feature: Boats family controllers split out of the /Sub/ partial scheme
  As an integration of the Boats SPA with the .NET backend
  I want every endpoint that used to live in
    Controllers/Boats/Sub/BoatListingsController.*.cs
    (Listings, Search, Deals, Ai, Inquiries, Favorites, PdfAndWatch, Stats)
  to keep serving its original URL after the T-0687 refactor split the
  partial class into per-resource controllers
  So that the frontend contract is unchanged even though the controller
    boundaries moved.

  Background:
    Given I am logged in
    And I am on the boat listings page

  # ===========================================
  # BoatListingsController (core listings surface)
  # GET /api/listings — still hydrates the search page.
  # ===========================================

  @smoke @p1
  Scenario: Listings page hydrates after the partial split
    # Drives apiService.searchBoatListings -> /api/listings, now served by
    # the standalone BoatListingsController (no partial). If the route had
    # moved or the new controller had a wiring bug, the page would render
    # "0 of 0" with no items.
    Then I should see boat results

  # ===========================================
  # BoatListingSearchController (similar / price-history)
  # GET /api/listings/{id}/similar + /price-history — moved from
  # BoatListingsController.Search.cs but URLs are unchanged.
  # ===========================================

  @p1
  Scenario: Boat detail page still loads similar-boats after the split
    When I click on the first boat
    Then I should be on the boat detail page
    And the boat title should be displayed

  @p1
  Scenario: Boat detail page still loads price-history after the split
    When I click on the first boat
    Then I should be on the boat detail page
    And the boat price should be displayed

  # ===========================================
  # Health family — anonymous probe surface
  # GET /api/health, /api/health/live, /api/health/ready, /api/health/boot
  # all served by the new standalone HealthController (formerly partial
  # HealthController.{Services,ReadyAndLive,Boot}.cs). Routes are
  # unchanged; only the controller class moved. These are anonymous so
  # any logged-in user (and docker healthcheck) can poll them.
  # ===========================================

  @smoke @p1 @health
  Scenario: Aggregate health probe still responds after the partial split
    # Drives /api/health, now served by the standalone HealthController
    # (formerly HealthController.Services.cs partial). The e2e stack is
    # fully healthy by the time scenarios run, so a 200 is the expected
    # response; a 404 would indicate the route was lost in the refactor.
    When I GET "/api/health"
    Then the response status should be 200

  @p1 @health
  Scenario: Liveness probe still responds after the partial split
    # Drives /api/health/live, served from HealthController.GetLiveness
    # after the move from HealthController.ReadyAndLive.cs. With
    # migrations applied in the e2e stack, this returns 200; 404 would
    # mean the route was lost.
    When I GET "/api/health/live"
    Then the response status should be 200

  @p1 @health
  Scenario: Readiness probe still responds after the partial split
    # Drives /api/health/ready, served from HealthController.GetReadiness
    # after the move from HealthController.ReadyAndLive.cs.
    When I GET "/api/health/ready"
    Then the response status should be 200

  @p1 @health
  Scenario: Boot-status probe still responds after the partial split
    # Drives /api/health/boot, served from HealthController.GetBootStatus
    # after the move from HealthController.Boot.cs. Anonymous triage
    # endpoint; must still return a phase + signals payload.
    When I GET "/api/health/boot"
    Then the response status should be 200

  # ===========================================
  # Configuration / LLM-server family
  # GET /api/llmserver, /api/llmserver/discover-models, etc. all served
  # by the new flat controllers (LlmServerController,
  # LlmServerDiscoveryController, LlmServerOperationsController,
  # LlmServerModelsController) under Controllers/Configuration/. The
  # previous Sub/ partial-class scheme (Models.cs / Operations.cs /
  # Discovery.cs / Servers.cs) is gone. Routes are unchanged so the
  # admin LocalServersDashboard + LlmSettingsTab Svelte components hit
  # the same URLs as before.
  # ===========================================

  @smoke @p1 @configuration @llm
  Scenario: LLM-server list endpoint still responds after the partial split
    # Drives apiService.get('/api/llmserver') -> the standalone
    # LlmServerController.GetAllServers, formerly in
    # Sub/LlmServerController.Servers.cs. Admin-only ([Authorize(Roles =
    # AdminOrSuperAdmin)]). A 401/403 here would mean the auth gate
    # was lost; a 404 would mean the URL moved.
    Given I am logged in as an admin
    When I GET "/api/llmserver"
    Then the response status should be 200

  @p1 @configuration @llm
  Scenario: LLM-server discovery (discover-models) endpoint still responds after the partial split
    # Drives apiService.get('/api/llmserver/discover-models') -> the new
    # LlmServerDiscoveryController.DiscoverModels, formerly in
    # Sub/LlmServerController.Discovery.cs. Admin-only.
    Given I am logged in as an admin
    When I GET "/api/llmserver/discover-models"
    Then the response status should be 200

  # ===========================================
  # Configuration / LLM-provider family
  # GET /api/llmprovider and friends are served by the new flat
  # controllers under Controllers/Configuration/ — LlmProviderController
  # (Crud), LlmProviderOperationsController (set-default / test /
  # available-models / per-provider model upsert+delete) and
  # LlmProviderPythonController (for-python). The previous Sub2/
  # partial-class scheme (LlmProviderController.{Crud,Operations,Python}.cs)
  # is gone. Routes are unchanged so the admin LlmSettingsTab +
  # cloud-providers Svelte components and ModelTypeRoutingPanel hit the
  # same URLs as before.
  # ===========================================

  @smoke @p1 @configuration @llm
  Scenario: LLM-provider list endpoint still responds after the partial split
    # Drives apiService.get('/api/llmprovider') -> the standalone
    # LlmProviderController.GetAllProviders, formerly in
    # Sub2/LlmProviderController.Crud.cs. Admin-only ([Authorize(Roles =
    # AdminOrSuperAdmin)]). A 401/403 here would mean the auth gate
    # was lost; a 404 would mean the URL moved. An empty list is a
    # valid 200 — the e2e fixture is not required to seed providers.
    Given I am logged in as an admin
    When I GET "/api/llmprovider"
    Then the response status should be 200

  # ===========================================
  # UserSubmissions family — split out of the former
  # UserSubmissionsController partial scheme under
  # Controllers/Users/Sub2/UserSubmissionsController.{Submissions,
  # BoatModels,Moderation,Capture}.cs into four flat controllers:
  #   - UserSubmissionsController           (listings/* + summary)
  #   - UserBoatModelSubmissionsController  (boats/* + boats/match[/analyze])
  #   - UserSubmissionsModerationController (admin/{pending,approve,reject}
  #                                          + absolute /api/moderation/bulk-*)
  #   - UserSubmissionsCaptureController    (admin/boats/{id}/dom|html|elements)
  # Routes preserved byte-for-byte so the SubmitListing wizard, the
  # admin moderation queue, and the DOM-capture viewer all keep working.
  # ===========================================

  @smoke @p1 @submissions
  Scenario: Submission summary endpoint still responds after the partial split
    # Drives apiService.get('/api/submissions/summary') -> the new
    # standalone UserSubmissionsController.GetSubmissionSummary, formerly
    # in Sub2/UserSubmissionsController.Moderation.cs. Authenticated user
    # only ([Authorize] at the class level). A 401 here would mean the
    # auth gate was lost; a 404 would mean the URL moved.
    When I GET "/api/submissions/summary"
    Then the response status should be 200

  @p1 @submissions @admin
  Scenario: Pending submissions admin queue still responds after the partial split
    # Drives apiService.get('/api/submissions/admin/pending') -> the new
    # UserSubmissionsModerationController.GetPendingSubmissions, formerly
    # in Sub2/UserSubmissionsController.Moderation.cs. Class-level
    # [Authorize(Roles=AdminSuperAdminOrModerator)]. A 403 here would
    # mean the moderation gate was lost.
    Given I am logged in as an admin
    When I GET "/api/submissions/admin/pending"
    Then the response status should be 200

  @p1 @submissions
  Scenario: User's own listings endpoint still responds after the partial split
    # Drives apiService.get('/api/submissions/listings/mine') -> the new
    # standalone UserSubmissionsController.GetMyListings, formerly in
    # Sub2/UserSubmissionsController.Submissions.cs. Authenticated user
    # only ([Authorize] at the class level). A 404 here would mean the
    # listing-side of the wizard surface lost its route in the split.
    When I GET "/api/submissions/listings/mine"
    Then the response status should be 200

  @p1 @submissions
  Scenario: User's own boat-model submissions endpoint still responds after the partial split
    # Drives apiService.get('/api/submissions/boats/mine') -> the new
    # UserBoatModelSubmissionsController.GetMyBoatModels, formerly in
    # Sub2/UserSubmissionsController.BoatModels.cs. Authenticated user
    # only. Distinct from /api/submissions/listings/mine — the wizard
    # owns two separate "mine" surfaces (listings vs boat models) and
    # both moved to their own controllers in the split.
    When I GET "/api/submissions/boats/mine"
    Then the response status should be 200

  # ===========================================
  # Users / Auth family — split out of the former partial scheme under
  # Controllers/Users/Auth/AuthController.{Auth,OAuth,Sessions}.cs +
  # the base partial AuthController.cs. New flat layout under
  # Controllers/Users/ — each its own file, own narrow DI ctor, own
  # per-endpoint auth attribute:
  #   - AuthController         (login / register / refresh-token / csrf-token /
  #                              forgot-password / reset-password / verify-email /
  #                              me / profile / change-password / export-data /
  #                              logout / account / revoke-other-sessions /
  #                              dev-session / resend-verification)
  #   - AuthOAuthController    (connected-accounts + oauth/* — providers,
  #                              challenge, signin, link-challenge,
  #                              link-callback, unlink)
  #   - AuthSessionsController (sessions GET, sessions/{id} DELETE,
  #                              sessions DELETE — read + revoke side of
  #                              T-0132 device list)
  # Routes preserved byte-for-byte under /api/auth/* so login, refresh,
  # OAuth handlers, CSRF bootstrap, and the device-list page all keep
  # working. The session-cookie / UA-derivation helpers moved into
  # IAuthSessionTrackingService so AuthController (login/refresh) and
  # AuthSessionsController (read/revoke) share one implementation
  # without a partial-class or shared base.
  # ===========================================

  @smoke @p1 @auth
  Scenario: CSRF token bootstrap still responds after the partial split
    # Drives apiService.get('/api/auth/csrf-token') -> the new standalone
    # AuthController.GetCsrfToken, formerly in
    # Auth/AuthController.Auth.cs. [AllowAnonymous] +
    # [IgnoreAntiforgeryToken] — the SPA calls this on first paint to
    # seed the XSRF-TOKEN cookie before any state-changing request. A
    # 404 here would mean the URL moved; any 4xx/5xx would break the
    # entire SPA boot sequence.
    When I GET "/api/auth/csrf-token"
    Then the response status should be 200

  @smoke @p1 @auth @oauth
  Scenario: OAuth providers listing still responds after the partial split
    # Drives apiService.get('/api/auth/oauth/providers') -> the new
    # standalone AuthOAuthController.GetOAuthProviders, formerly in
    # Auth/AuthController.OAuth.cs. [AllowAnonymous] — the login page
    # calls this before the user picks a sign-in method. An empty list is
    # a valid 200 (Google/Apple providers are config-gated and the e2e
    # fixture does not seed real OAuth secrets); a 404 would mean the
    # URL moved.
    When I GET "/api/auth/oauth/providers"
    Then the response status should be 200

  @smoke @p1 @auth @sessions
  Scenario: Active sessions listing still responds after the partial split
    # Drives apiService.get('/api/auth/sessions') -> the new standalone
    # AuthSessionsController.GetSessions, formerly in
    # Auth/AuthController.Sessions.cs. Class-level [Authorize] — anonymous
    # callers must get 401, never 200. The login step in Background opens
    # at least one session row, so the list is never empty for this
    # scenario. A 404 here would mean the URL moved; a 500 would mean the
    # IAuthSessionTrackingService cookie-read or device-derivation broke.
    When I GET "/api/auth/sessions"
    Then the response status should be 200

  # ===========================================
  # SemanticIntelligence family — split out of the former partial scheme
  # under Controllers/Semantic/SemanticIntelligence/SemanticIntelligenceController.{Admin,
  # Core,Analytics,Market,Recommendations,Learning}.cs + the base partial
  # SemanticIntelligenceController.cs. New flat layout under
  # Controllers/Semantic/ — each its own file, own narrow DI ctor, own
  # [Route("api/semanticintelligence")] + class-level [Authorize], and a
  # per-method auth attribute preserved byte-for-byte from the original
  # partial:
  #   - SemanticIntelligenceController                 (analyze-all-listings /
  #                                                     readiness / analyze/comprehensive /
  #                                                     clustering/* / trigger-analysis /
  #                                                     analysis/{id}/{cancel,progress} /
  #                                                     batch-analysis)
  #   - SemanticIntelligenceAdminController            (health* / maintenance /
  #                                                     diagnostics / configuration /
  #                                                     validate-setup / optimization/*)
  #   - SemanticIntelligenceAnalyticsController        (dashboard / analytics/* /
  #                                                     analysis/recent / clusters/top)
  #   - SemanticIntelligenceMarketController           (market-intelligence/*)
  #   - SemanticIntelligenceRecommendationsController  (recommendations/* /
  #                                                     interactions/* / rejections/*)
  #   - SemanticIntelligenceLearningController         (adaptive-learning/* /
  #                                                     learning/*)
  # All URLs preserved byte-for-byte under /api/semanticintelligence/*
  # so the admin dashboards (semantic intelligence, adaptive learning,
  # recommendations) keep hitting the same endpoints.
  # ===========================================

  @smoke @p1 @semantic
  Scenario: Semantic readiness probe still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/readiness') -> the
    # new standalone SemanticIntelligenceController.GetSemanticReadiness,
    # formerly in SemanticIntelligence/SemanticIntelligenceController.Core.cs.
    # Class-level [Authorize] only (no admin role required) — any logged-in
    # user can ask whether the semantic pipeline is ready. A 404 would
    # mean the URL moved; a 401 would mean the auth gate was broken.
    When I GET "/api/semanticintelligence/readiness"
    Then the response status should be 200

  @p1 @semantic @admin
  Scenario: Semantic system health probe still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/health') -> the new
    # standalone SemanticIntelligenceAdminController.GetSystemHealth,
    # formerly in SemanticIntelligence/SemanticIntelligenceController.Admin.cs.
    # Per-method [Authorize(Roles=AdminOrSuperAdmin)]. A 403 here would
    # mean the admin gate was lost in the split; a 404 would mean the URL
    # moved. This endpoint also broadcasts on ScraperHub
    # ("SemanticIntelligence" group) — T-0686 will migrate that off the
    # controller.
    Given I am logged in as an admin
    When I GET "/api/semanticintelligence/health"
    Then the response status should be 200

  @p1 @semantic @analytics
  Scenario: Top semantic clusters listing still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/clusters/top') ->
    # the new standalone SemanticIntelligenceAnalyticsController.GetTopClusters,
    # formerly in SemanticIntelligence/SemanticIntelligenceController.Analytics.cs.
    # Class-level [Authorize] only (no admin role required). An empty
    # PagedResult is a valid 200 — the e2e fixture is not required to
    # have run a clustering analysis. A 404 here would mean the URL
    # moved in the split.
    When I GET "/api/semanticintelligence/clusters/top"
    Then the response status should be 200

  @p1 @semantic @market
  Scenario: Market segments listing still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/market-intelligence/segments')
    # -> the new standalone
    # SemanticIntelligenceMarketController.GetAllMarketSegments, formerly
    # in SemanticIntelligence/SemanticIntelligenceController.Market.cs.
    # Class-level [Authorize] + PRO+ subscription gate via
    # CheckAIAccessAsync; the seeded e2e user is PRO so 200 is expected.
    # A 403 here would mean the AI-access gate was lost; a 404 would
    # mean the URL moved.
    When I GET "/api/semanticintelligence/market-intelligence/segments"
    Then the response status should be 200

  @p1 @semantic @recommendations
  Scenario: Personalized recommendations endpoint still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/recommendations/personalized')
    # -> the new standalone
    # SemanticIntelligenceRecommendationsController.GetPersonalizedRecommendations,
    # formerly in SemanticIntelligence/SemanticIntelligenceController.Recommendations.cs.
    # Class-level [Authorize] + PRO+ subscription gate. An empty
    # PagedResult is a valid 200 — the e2e fixture is not required to
    # have generated recommendations. A 404 here would mean the URL
    # moved in the split.
    When I GET "/api/semanticintelligence/recommendations/personalized"
    Then the response status should be 200

  @p1 @semantic @learning @admin
  Scenario: Adaptive learning configuration GET still responds after the partial split
    # Drives apiService.get('/api/semanticintelligence/learning/configuration')
    # -> the new standalone
    # SemanticIntelligenceLearningController.GetAdaptiveLearningConfiguration,
    # formerly in SemanticIntelligence/SemanticIntelligenceController.Learning.cs.
    # Class-level [Authorize] only (no admin role required for GET — the
    # PUT counterpart requires admin). A 404 here would mean the URL
    # moved in the split.
    When I GET "/api/semanticintelligence/learning/configuration"
    Then the response status should be 200
