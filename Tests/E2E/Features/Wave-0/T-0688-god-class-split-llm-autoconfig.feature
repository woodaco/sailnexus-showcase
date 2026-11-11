@e2e @llm-autoconfig @god-class-split @p1 @t-0688
Feature: LLM auto-config service family split out of the /Sub/ partial scheme
  As an integration of the admin LLM-server admin UI with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Configuration/LlmModelAutoConfigService.cs +
    Services/Configuration/Sub/LlmModelAutoConfigService.{AutoConfigure,DetectDimension,Discover,RegisterModels}.cs
  to keep serving its original URL after the T-0688 Wave C refactor split
  the one god-service behind ILlmModelAutoConfigService into four narrow
  interfaces (+ two internal helpers):
    ILlmModelAutoConfigurator       (AutoConfigureAsync)
    ILlmModelDiscoveryService       (DiscoverModelsAsync, DiscoverModelsFromServerAsync)
    ILlmEmbeddingDimensionDetector  (DetectEmbeddingDimensionAsync)
    ILlmServerRegistrationService   (TestServersAndRegisterModelsAsync — invoked from
                                     Program.cs background task + AdminDatabaseResetManager)
    ILlmServerModelConfigSync       (internal upsert/stale-cleanup helper shared by
                                     the auto-configurator and the registration service)
    LlmModelClassifier              (internal static — name → capability flags and
                                     installed/configured model-name matching)
  So that LlmServerDiscoveryController (single flat controller, no partial)
  keeps hitting the same Python pipeline and DB shape behind the three narrow
  service dependencies that replaced the god ILlmModelAutoConfigService.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # ILlmModelAutoConfigurator — auto-configure
  # POST /api/llmserver/auto-configure — formerly served by
  # Services/Configuration/Sub/LlmModelAutoConfigService.AutoConfigure.cs's
  # AutoConfigureAsync on the god ILlmModelAutoConfigService. Now served
  # by the narrow ILlmModelAutoConfigurator.AutoConfigureAsync. Admin-only.
  # Returns 200 with an AutoConfigResult even when no LLM servers are
  # reachable in the e2e fixture (Success=true + warning collection) —
  # a 404 here would mean the URL moved, a 500 would mean the service
  # threw rather than returning a typed result.
  # ===========================================

  @smoke @p1 @llm-autoconfig @auto-configure
  Scenario: LLM auto-configure endpoint still responds after the god-service split
    When I POST to "/api/llmserver/auto-configure" with no body
    Then the response status should be 200

  # ===========================================
  # ILlmModelDiscoveryService — bulk discovery
  # GET /api/llmserver/discover-models — formerly served by
  # Services/Configuration/Sub/LlmModelAutoConfigService.Discover.cs's
  # DiscoverModelsAsync on the god ILlmModelAutoConfigService. Now served
  # by the narrow ILlmModelDiscoveryService.DiscoverModelsAsync. Admin-only.
  # Returns a 200 with [] when no LLM servers are configured / reachable
  # in the e2e fixture; a 404 would mean the URL moved.
  # ===========================================

  @p1 @llm-autoconfig @discover
  Scenario: LLM model-discovery endpoint still responds after the god-service split
    When I GET "/api/llmserver/discover-models"
    Then the response status should be 200

  # ===========================================
  # ILlmEmbeddingDimensionDetector — per-server probe
  # GET /api/llmserver/{id}/detect-embedding-dimension — formerly served
  # by Services/Configuration/Sub/LlmModelAutoConfigService.DetectDimension.cs's
  # DetectEmbeddingDimensionAsync on the god ILlmModelAutoConfigService.
  # Now served by the narrow
  # ILlmEmbeddingDimensionDetector.DetectEmbeddingDimensionAsync.
  # Admin-only. Returns 404 if the server ID doesn't exist — that's the
  # signal we care about here (the URL is reachable and the controller
  # delegated to ConfigurationManager.GetLlmServerAsync before touching
  # the dimension detector). A 401 would mean the auth gate was lost.
  # ===========================================

  @p1 @llm-autoconfig @embedding-dimension
  Scenario: LLM embedding-dimension-detection endpoint still routes after the god-service split
    When I GET "/api/llmserver/999999/detect-embedding-dimension?modelName=nomic-embed-text"
    Then the response status should be 404

  # ===========================================
  # Health-refresh path still works after the split (defensive — exercises
  # the LlmServerDiscoveryController ctor that now takes the three narrow
  # interfaces; if DI couldn't satisfy the new ctor the controller would
  # 500 on first request).
  # ===========================================

  @p1 @llm-autoconfig @health-refresh
  Scenario: LLM server health-refresh endpoint still responds after the god-service split
    When I POST to "/api/llmserver/refresh-health" with no body
    Then the response status should be 200
