@e2e @python-llm @god-class-split @p1 @t-0688
Feature: PythonLlmClient family split out of the /Sub/ partial scheme
  As an integration of the .NET backend with the Python LLM router
  I want every endpoint that used to be served by the partial-class
    Services/Integration/PythonLlmClient.cs +
    Services/Integration/Sub/PythonLlmClient.{Generation,MarketAndValue,Router,SearchAndExtract}.cs
  to keep serving its original URL after the T-0688 Wave C refactor split
  the one god-client behind IPythonLlmClient into four narrow interfaces:
    ILlmGenerationClient        (GenerateText / AnalyzeBoatCondition /
                                 GenerateMarketPrediction)
    ILlmMarketAndValueClient    (MarketContextNarrative / EstimateMarketValue /
                                 NegotiationStrategy / VerifyAuthenticity)
    ILlmSearchAndExtractClient  (ProcessNaturalLanguageSearch / ExtractData /
                                 ResearchBoat)
    ILlmRouterClient            (RouterStatus / LoadBalancerMetrics /
                                 PingRouter / ResetCircuit / ResetAllCircuits)
  Backed by a single shared PythonLlmClientHttp helper that owns the typed
  HttpClient + auth-handler pipeline + readiness latch + config cache.
  So that every controller / service / manager that used to take the god
  IPythonLlmClient now takes the narrowest of the four interfaces it
  actually needs, with no behavioral changes to URL, auth, or Python
  call shape.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # ILlmSearchAndExtractClient — boat research (tool-calling)
  # POST /api/market/research-boat — formerly served by MarketController
  # depending on the god IPythonLlmClient.ResearchBoatAsync. Now served by
  # MarketController depending on the narrow ILlmSearchAndExtractClient
  # (3 methods). Class-level [Authorize]; a 401 here would mean the auth
  # gate was lost, a 404 would mean the URL moved. With BoatMake required
  # but empty, a 400 is the expected response — proves the controller is
  # wired and the narrow client dep resolved without DI errors.
  # ===========================================

  @smoke @p1 @python-llm @search-and-extract
  Scenario: Market research-boat endpoint still 400s on empty BoatMake after the god-client split
    When I POST "/api/market/research-boat" with JSON:
      """
      { "boatMake": "", "boatModel": "" }
      """
    Then the response status should be 400

  # ===========================================
  # ILlmSearchAndExtractClient — boat research via LlmController
  # POST /api/Llm/research-boat — formerly served by LlmController
  # depending on the god IPythonLlmClient. Now served by LlmController
  # depending on the narrow ILlmSearchAndExtractClient. Class-level
  # [Authorize] + per-method [Authorize] + Pro+ subscription gate; admin
  # users without an active Pro+ subscription should hit the gate
  # (403 with feature=ai_features). Either 200 (Pro+ admin) or 403
  # (gated admin) is acceptable — both prove the controller wired up
  # the new narrow client and the URL still routes.
  # ===========================================

  @p1 @python-llm @search-and-extract
  Scenario: LLM research-boat endpoint still responds after the god-client split
    When I POST "/api/Llm/research-boat" with JSON:
      """
      { "boatMake": "Catalina", "boatModel": "355" }
      """
    Then the response status should be one of 200, 403, 502, 504

  # ===========================================
  # ILlmGenerationClient — text generation
  # POST /api/scrapers/python-llm/generate-text — formerly served by
  # ScraperDashboardController depending on the god IPythonLlmClient
  # via [FromServices]. Now served by ScraperDashboardController
  # taking the narrow ILlmGenerationClient via [FromServices]. Admin-only.
  # The controller catches exceptions and returns 200 even when the LLM
  # is unavailable (success=false in the body), so 200 is the expected
  # response shape; a 404 would mean the URL moved, a 401/403 would mean
  # the auth gate broke.
  # ===========================================

  @p1 @python-llm @generation
  Scenario: Scraper-dashboard LLM text-generation endpoint still responds after the god-client split
    When I POST "/api/scrapers/python-llm/generate-text" with JSON:
      """
      { "prompt": "ping", "maxTokens": 16, "temperature": 0.1 }
      """
    Then the response status should be 200

  # ===========================================
  # ILlmSearchAndExtractClient — data extraction
  # POST /api/scrapers/python-llm/extract-data — formerly served by
  # ScraperDashboardController depending on the god IPythonLlmClient.
  # Now served by ScraperDashboardController taking the narrow
  # ILlmSearchAndExtractClient via [FromServices]. Admin-only. The
  # ExtractDataAsync implementation returns "{}" on any failure and the
  # controller wraps that as success=true, so 200 is the expected
  # response even if the Python worker can't be reached.
  # ===========================================

  @p1 @python-llm @search-and-extract
  Scenario: Scraper-dashboard LLM data-extraction endpoint still responds after the god-client split
    When I POST "/api/scrapers/python-llm/extract-data" with JSON:
      """
      { "html": "<html></html>", "extractionTemplate": "{}" }
      """
    Then the response status should be 200

  # ===========================================
  # ILlmRouterClient — router ping + status via communication-test
  # POST /api/communication-test/test-end-to-end (exercises
  # TestLocalLlmService which calls ILlmRouterClient.PingRouterAsync +
  # GetRouterStatusAsync). Formerly served by
  # ServiceCommunicationTestController depending on the god
  # IPythonLlmClient. Now served by the narrow ILlmRouterClient
  # (5 methods: status / metrics / ping / reset / reset-all).
  # Admin-only. The controller aggregates all sub-tests and returns 200
  # with per-step pass/fail flags — a 200 with the LLM step present in
  # the response is what proves the narrow client resolved.
  # ===========================================

  # @ignore: CommunicationTestController (/api/communication-test/*) no longer
  # @ignore: exists — the router ping/reset surface has no HTTP route to probe.
  # @ignore: Re-enable when a route exposes IPythonLlmRouterClient.
  @p1 @python-llm @router @ignore
  Scenario: Communication-test end-to-end endpoint still responds after the god-client split
    When I POST "/api/communication-test/test-end-to-end" with JSON:
      """
      {}
      """
    Then the response status should be 200
