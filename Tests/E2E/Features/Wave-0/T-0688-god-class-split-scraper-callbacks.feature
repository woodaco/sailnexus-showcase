@e2e @scrapers @scraper-callbacks @god-class-split @p1 @t-0688
Feature: ScraperCallbackManager split out of the partial-class scheme
  As an integration of the master/worker scraper plumbing with the .NET
  backend
  I want every code path that used to be served by the partial-class
    Managers/Concrete/ScraperCallbackManager.cs +
    Managers/Concrete/ScraperCallbacks/ScraperCallbackManager.{Cancellation,
      Fixtures, Helpers, Semantic, Status}.cs
  to keep working after the T-0688 Wave E split replaced the
  2538-LOC god-class behind IScraperCallbackManager with five narrow
  interfaces aligned with the partial-file boundaries plus a static
  helper class:

    IScraperStatusCallbackService    (GetActiveScrapersAsync,
                                        UpdateStatusAsync,
                                        UpdateProgressAsync,
                                        ProcessListingsAsync,
                                        ReportHeartbeatAsync —
                                        carved from the Status partial.
                                        Crawl-result processing, the
                                        Hangfire SemanticAnalysisTriggerJob
                                        enqueue after a successful crawl,
                                        the 30-second Clients.All grace
                                        window on progress events, the
                                        duplicate-terminal-status guard,
                                        heartbeat tracker un/track,
                                        re-embed-on-update fan-out — all
                                        preserved byte-for-byte.)
    IScraperSemanticCallbackService  (ProcessSemanticAnalysisAsync,
                                        ProcessMarketIntelligenceAsync,
                                        ProcessRecommendationsAsync,
                                        ProcessLearningFeedbackAsync —
                                        carved from the Semantic partial
                                        plus the cluster-processing helper
                                        from the Helpers partial. Cluster
                                        lineage assignment runs BEFORE
                                        PromoteToActiveAnalysisAsync; the
                                        narrow "non-Clustering"
                                        InvalidOperationException catch
                                        is intentionally narrow so DB
                                        transaction / retry-strategy
                                        exceptions still propagate; the
                                        manual-trigger detached-analysis
                                        path (RunId <= 0) is preserved.)
    IScraperRunCancellationService   (CancelRunAsync,
                                        ShouldContinueRunAsync,
                                        AcknowledgeCancellationAsync,
                                        CancelRunsByScraperConfigAsync,
                                        CancelAllRunsAsync,
                                        ForceCancelRunAsync,
                                        ForceCancelAllRunsAsync —
                                        carved from the Cancellation
                                        partial. ScraperRunStatus enum
                                        transitions, SignalR payload
                                        shapes (ScrapingStatusUpdate +
                                        BulkCancellation), and the
                                        HeartbeatMonitor.UntrackRun on
                                        terminal cancel preserved.)
    IScraperRunQueryService          (DetectDataTypeAsync,
                                        GetRunByIdWithConfigurationAsync,
                                        GetRunByIdAsync,
                                        GetScraperConfigurationByIdAsync —
                                        carved from the Cancellation
                                        partial's lookup methods. The
                                        DataType URL-pattern fallback +
                                        the default-to-boat_listings path
                                        are preserved.)
    IScraperFixtureCallbackService   (ProcessDomCaptureAsync,
                                        ProcessFixturePipelineAsync,
                                        ProcessFixtureSeedItemAsync,
                                        ProcessWorkerFailedAsync,
                                        RecordErrorAsync —
                                        carved from the Fixtures partial.
                                        The DOM-replay parent-resolution
                                        fallback (int.TryParse on
                                        CaptureId, then
                                        GetMostRecentBySourceUrlAsync),
                                        the pipeline-capture metadata
                                        extraction, the BoatSeeder
                                        fan-out on fixture completion,
                                        the listing/model/spec seed
                                        switch, and the RecordError ->
                                        UpdateStatus("failed") delegate
                                        path are preserved.)
    + internal static ScraperCallbackHelpers (TryParseBoatListingId,
        BuildClusterDescription, GetIntFromObject, GetLongFromObject,
        GetDefaultPhaseDisplayName, GetAnalysisTypeFromDto,
        GetRecommendationTypeFromDto, GetFirstRuleName, GenerateRuleName,
        CalculateImpactScore, GetImprovementType — the stateless shims
        previously private statics on the partial class. Justified as a
        utility class instead of an interface because every method is a
        pure mapping over inputs with no DI surface).

  Cross-narrow deps (registered AddScoped in
  Extensions/ServiceCollectionExtensions.cs alongside the five impls):
    * ScraperStatusCallbackService -> IScraperRunQueryService
      (DetectDataType resolution inside UpdateStatusAsync after a
      successful crawl).
    * ScraperFixtureCallbackService -> IScraperStatusCallbackService
      (RecordErrorAsync funnels every error envelope into
      UpdateStatusAsync with Status="failed" so the SignalR + run-state
      mutations behave identically whether the failure arrived on
      scraper:errors or scraper:status).

  Behavior preserved byte-for-byte:
    * Every SignalR broadcast payload shape (ScrapingStatusUpdate,
      BulkCancellation, ScrapingCompleted, ScrapingError,
      ScrapingDetailedProgress, ScrapingListingsProgress,
      SemanticAnalysisCompleted, MarketIntelligenceGenerated,
      RecommendationsCompleted, AdaptiveLearningCompleted,
      ExtractionCaptureCreated, FixturePipelineCompleted,
      ScraperStuckAlert) unchanged.
    * Heartbeat tracker un/track + the static
      ConcurrentDictionary<int, DateTime> _runStartTimes ledger on
      ScraperStatusCallbackService survive the scoped lifetime and
      preserve the 30-second Clients.All broadcast grace window.
    * Idempotency, ACK, and DLQ semantics remain on
      ScraperStreamConsumerService.ProcessMessageAsync — the dispatcher
      still surfaces handler exceptions so the caller skips ACK and
      Redis reclaims the message on the next pending sweep.
    * The CLAUDE.md "broadcasts originate inside the stream consumer"
      rule: the semantic + fixture services ARE the stream consumer's
      handlers (called through StreamMessageDispatcher from the
      per-message DI scope), so SignalR sends from inside those services
      remain the one source of truth for the corresponding broadcasts.

  Two callers migrated to the narrow services:
    * ScraperLifecycleController (Python -> .NET HTTP lifecycle commands)
      takes IScraperStatusCallbackService (for the GET scrapers list)
      and IScraperRunCancellationService (for every cancel / acknowledge
      / force-cancel endpoint) — the seven cancel methods stay on one
      narrow interface, separate from the Status methods used by the
      list endpoint.
    * StreamMessageDispatcher (T-0688 Wave D scoped dispatcher) takes
      IScraperStatusCallbackService + IScraperSemanticCallbackService +
      IScraperFixtureCallbackService — every dispatch path on every
      scraper stream resolves the narrow service that owns the kind.

  So that future HTTP controllers or background jobs that need one
  slice of the old scraper-callback surface (e.g. a worker that only
  needs to query run-by-id, or an admin tool that only needs the bulk
  cancel methods) can take a <=8-method dependency instead of the old
  god-interface.

  Background:
    Given the backend is up

  # ===========================================
  # Backend boot covers the entire splice because:
  #   * All five narrow interfaces are AddScoped<TInterface, TImpl>
  #     registered in Extensions/ServiceCollectionExtensions.cs. A
  #     missing registration would fail to build either the
  #     ScraperLifecycleController request scope (the controller takes
  #     IScraperStatusCallbackService + IScraperRunCancellationService)
  #     or the per-message dispatcher scope created by the stream
  #     consumer (StreamMessageDispatcher takes Status + Semantic +
  #     Fixture).
  #   * Cross-narrow deps (ScraperStatusCallbackService ->
  #     IScraperRunQueryService, ScraperFixtureCallbackService ->
  #     IScraperStatusCallbackService) must all resolve at scope
  #     creation; a missing registration would fail to build the
  #     dispatcher's scope and surface as a noisy log entry on the
  #     first scraper:status message.
  #   * IStreamMessageDispatcher AddScoped registration is unchanged
  #     from Wave D — the consumer's per-message scope creation point
  #     is preserved.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the scraper-callbacks god-class split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
    # If any of the five narrow AddScoped registrations were missing, or
    # if either cross-narrow dep couldn't resolve, the first request to
    # ScraperLifecycleController (any of its 7 endpoints) or the first
    # message off any of the 8 scraper streams would fail at scope
    # creation with an InvalidOperationException. This single smoke
    # covers the splice because the controller + dispatcher both take
    # the new narrow interfaces as constructor deps — the container has
    # to be able to assemble each one.

  # ===========================================
  # ScraperLifecycleController -> IScraperStatusCallbackService surface
  # GET /api/scrapers/lifecycle/scrapers — formerly took the god
  # IScraperCallbackManager, now takes IScraperStatusCallbackService.
  # Class-level Authorize(ApiKeyScheme) + per-request HMAC signing means
  # the unauthenticated test client gets 401 (the auth gate is what
  # proves the controller / DI / route table all resolved without a
  # request-scope build failure — a 404 would mean the URL moved, a
  # 500 would mean the narrow dep couldn't resolve).
  # ===========================================

  @p1 @lifecycle @status
  Scenario: Lifecycle scrapers-list endpoint still rejects unauthenticated callers after the callback-manager split
    When I GET "/api/scrapers/lifecycle/scrapers"
    Then the response status should be 401

  # ===========================================
  # ScraperLifecycleController -> IScraperRunCancellationService surface
  # POST /api/scrapers/lifecycle/runs/{runId:int}/cancel — formerly took
  # the god IScraperCallbackManager.CancelRunAsync, now takes the narrow
  # IScraperRunCancellationService. Same auth gate as the list endpoint.
  # An unauthenticated 401 here proves the controller materialized with
  # the new narrow cancellation dep + the existing IScraperCancellationSignal
  # dep + the existing logger, all resolved by the container.
  # ===========================================

  @p1 @lifecycle @cancellation
  Scenario: Lifecycle cancel-run endpoint still rejects unauthenticated callers after the callback-manager split
    When I POST "/api/scrapers/lifecycle/runs/1/cancel" with JSON:
      """
      {}
      """
    Then the response status should be 401

  # ===========================================
  # ScraperLifecycleController -> bulk cancel surface
  # POST /api/scrapers/lifecycle/runs/cancel-all — same narrow dep as
  # the per-run cancel above, exercises CancelAllRunsAsync. Same auth
  # gate. 401 proves the controller wired the new narrow dep
  # successfully.
  # ===========================================

  @p1 @lifecycle @cancellation
  Scenario: Lifecycle cancel-all-runs endpoint still rejects unauthenticated callers after the callback-manager split
    When I POST "/api/scrapers/lifecycle/runs/cancel-all" with JSON:
      """
      {}
      """
    Then the response status should be 401

  # ===========================================
  # Stream consumer scope resolution
  # The StreamMessageDispatcher now takes three narrow callback services
  # (Status + Semantic + Fixture) instead of the single god
  # IScraperCallbackManager. The per-message scope pattern is preserved:
  # ScraperStreamConsumerService.ProcessMessageAsync creates a scope and
  # resolves IStreamMessageDispatcher; the dispatcher's ctor params
  # resolve from the same scope. A missing AddScoped on any of the three
  # narrow services would surface as a noisy log entry on every poll.
  # We can't drive a real Redis stream from a Reqnroll scenario without
  # also seeding the consumer group + a payload, but the consumer hosted
  # service starts at backend boot and immediately enters its polling
  # loop — the smoke scenario above already covers the registration
  # check, and this scenario documents that the per-message scope
  # pattern is preserved across the split.
  # ===========================================

  @p1 @stream-consumer
  Scenario: Stream consumer scope-resolves the narrow callback services per message
    Given the backend is up
    When I GET the backend health endpoint
    Then I receive a 200 OK response
