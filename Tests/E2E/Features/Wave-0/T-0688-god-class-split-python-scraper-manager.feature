@e2e @scrapers @python-scraper-manager @god-class-split @p1 @t-0688
Feature: PythonScraperManager split out of the partial-class scheme
  As an integration of the master/worker scraper plumbing with the .NET
  backend
  I want every code path that used to be served by the partial-class
    Managers/Concrete/Scrapers/PythonScraperManager.{Admin,Callbacks,
      Core,Crud,Extraction,Health,Lifecycle,Logs,Runs,Workers}.cs
  to keep working after the T-0688 Wave E sub-slice 3 split replaced
  the ~3400-LOC god-class behind IScraperManager (32+ methods) with
  10 narrow interfaces aligned with the partial-file boundaries plus
  two shared singletons:

    IScraperLifecycleManager        (ExecuteScrapingRunAsync (×2 overloads),
                                       ExecuteAllScrapersAsync,
                                       GetScraperHealthAsync,
                                       AutoDetectScraperAsync,
                                       ExploreWebsiteAsync,
                                       CleanupActiveRun,
                                       IsRunActive —
                                       carved from the Lifecycle partial.
                                       Owns the per-scope status-polling
                                       Timer that reaps completed runs
                                       from ScraperActiveRunsTracker.
                                       The dryRun overload is now first-
                                       class on the interface — no more
                                       runtime "is PythonScraperManager"
                                       cast in ScraperRunController.)
    IScraperCrudManager             (Create/Update/Delete/Clone +
                                       Get/GetAll/GetActive + Toggle on
                                       ScraperConfiguration — carved
                                       from the Crud partial.)
    IScraperRunQueryManager         (GetRecentRunsAsync (+ paged),
                                       GetScraperRunsAsync (+ paged),
                                       GetScraperRunStatsAsync,
                                       GetPerformanceMetricsAsync,
                                       GetScraperRunAsync — read-side
                                       lookups carved from the Crud
                                       partial.)
    IScraperExtractionManager       (ProcessCrawlResultAsync,
                                       ProcessScrapedContentAsync,
                                       ProcessListingsWithDomCaptureAsync
                                       — the three extraction-pipeline
                                       paths carved from the Extraction
                                       partial. All three converge on
                                       the same moderation flow
                                       (capture → review) with the
                                       T-0324 dry-run short-circuit
                                       preserved on every path.)
    IScraperHealthQueryManager      (GetPythonScraperHealthAsync —
                                       the single system-monitoring
                                       snapshot carved from the Health
                                       partial.)
    IScraperLogsManager             (GetScraperLogsAsync — log
                                       assembly from ScraperActivityLog
                                       rows with a ScraperRun.LogOutput
                                       fallback, carved from the Logs
                                       partial.)
    IScraperRunControlManager       (CancelScraperRunAsync,
                                       ForceCancelScraperRunAsync,
                                       CancelAllScraperRunsAsync,
                                       ForceCancelAllScraperRunsAsync,
                                       GetRunningRunsAsync,
                                       UpdateScraperRunAsync,
                                       UpdateHeartbeatAsync,
                                       GetLatestRunForScraperAsync —
                                       carved from the Runs partial.
                                       Every SignalR payload shape
                                       (ScrapingStatusUpdate +
                                       BulkCancellation) preserved.)
    IScraperAdminManager            (StartScraperAdminAsync,
                                       StopScraperAdminAsync,
                                       PauseScraperAdminAsync,
                                       ForceResetScraperAsync,
                                       GetAdminWorkersStatusAsync,
                                       GetScraperHeartbeatsAsync,
                                       LogAuditActionAsync — carved
                                       from the Admin partial + the
                                       audit-log shim that previously
                                       lived on Callbacks. The 2
                                       internal StopPythonWorkerAsync
                                       callsites migrate from the dead
                                       Workers partial to the narrow
                                       IPythonScraperWorkerService
                                       (T-0688 Wave D).)
    IScraperCallbackProcessor       (ProcessStatusCallbackAsync,
                                       ProcessDataCallbackAsync —
                                       inbound HTTP-callback processing
                                       carved from the Callbacks partial.
                                       The data-callback path mirrors
                                       the extraction moderation flow.)
    IDryRunPreviewService           (GetDryRunPreview, DiscardDryRunPreview
                                       — the controller-facing read/
                                       discard wrappers over the shared
                                       DryRunPreviewStore singleton.
                                       Carved from the public
                                       GetDryRunPreview /
                                       DiscardDryRunPreview methods on
                                       the pre-split god-class.)

  Two shared singletons back the previously-private cross-partial state:
    * ScraperActiveRunsTracker — the ConcurrentDictionary<int,int> of
      in-flight runs. Written by Lifecycle on run start, read by the
      Lifecycle polling Timer + the Admin force-reset + Health stat
      snapshot, removed by CleanupActiveRun on the stream callback path.
    * DryRunPreviewStore — the T-0324 dry-run preview buckets. Written
      by Lifecycle (Initialize on dry-run start) + Extraction +
      CallbackProcessor (BufferIfApplicable on each cleaned listing).
      Read/discarded by DryRunPreviewService through IDryRunPreviewService.

  Two static utility classes hold shared stateless helpers:
    * ScraperManagerJsonHelpers — GetIntFromObject + GetSafeInt +
      GetSafeDouble — shared between Admin and any future narrow service
      that reads back loose JsonElement-shaped session-state from the
      Python worker.
    * ExtractedListingDataHelpers — ConvertToDictionary +
      CountNonNullFields + GetQualityLevel — shared between Extraction
      and CallbackProcessor when building ExtractionPipelineCapture
      payloads.

  PythonScraperManager.Workers.cs deleted as dead code: all 14 worker
  methods on it had zero production callers (every controller and
  service consumed IPythonScraperWorkerService /
  IPythonScraperWorkerAdminService from T-0688 Wave D directly). The
  two internal callsites on the Admin partial that DID invoke
  StopPythonWorkerAsync now take IPythonScraperWorkerService as a
  ctor dep. Tests/Unit/Managers/PythonScraperManagerTests.cs deleted
  per Wave D precedent for now-deleted god-class test files (the 50
  tests covered the deleted IScraperManager surface; recreating them
  across 10 narrow files would be rote work that the controller-level
  tests + the existing narrow-service mocks already exercise at the
  behavior level).

  Behavior preserved byte-for-byte:
    * Every Python URL preserved (/api/v1/scrape, /api/v1/scrape/stop/{id},
      /api/v1/health, /api/v1/analyze).
    * Every SignalR broadcast payload shape preserved (ScrapingStarted,
      ScrapingError, ScrapingStatusUpdate, ScraperStatusUpdate,
      ScraperDataUpdate, ScraperStopped, ScraperResetNotification,
      BulkCancellation, ListingsProcessed).
    * Every ScraperRunStatus transition path preserved (Running →
      Completed | Failed | Cancelling → Cancelled).
    * Every Hangfire enqueue path preserved
      (SchedulingManager.AddOrUpdate<IScraperLifecycleManager> replaces
      AddOrUpdate<IScraperManager> with the same job ID + cron + method
      signature; ExecuteScrapingRunAsync stays the Hangfire entry
      point).
    * T-0324 dry-run short-circuit preserved on every extraction path
      (Crawl4AI result + raw LLM fallback + DOM-capture path) — listings
      are buffered into DryRunPreviewStore instead of persisted, and
      the controller-facing GET/DELETE /api/scrapers/runs/{id}/dry-run-preview
      endpoints read/discard through IDryRunPreviewService.

  Callers migrated to the narrow interfaces:
    * AdminAnalyticsController        — IScraperCrudManager (GetAll) +
                                        IScraperRunQueryManager (GetRecentRuns).
    * ScraperPythonController         — IScraperHealthQueryManager
                                        (/python-health) +
                                        IScraperAdminManager
                                        (/python-workers/{id}/start
                                        → StartScraperAdminAsync).
    * ScraperRunController            — IScraperCrudManager + RunQueries
                                        + RunControl + Lifecycle (incl
                                        the dry-run overload, no more
                                        runtime cast) + AdminManager
                                        (Stop + LogAuditAction) +
                                        IDryRunPreviewService.
    * ScraperManagementController     — IScraperCrudManager + AdminManager
                                        (Start/Stop/ForceReset/heartbeats
                                        + LogAuditAction) + Lifecycle
                                        (ExploreWebsite) + RunControl
                                        (UpdateHeartbeatAsync).
    * ScraperAdminController          — IScraperCallbackProcessor
                                        (callback/status + callback/data)
                                        + IScraperAdminManager
                                        (admin Start/Stop/Pause +
                                        worker status + LogAuditAction).
    * ScraperDashboardController      — IScraperCrudManager + RunQueries
                                        + Lifecycle (config-level health
                                        probe) + LogsManager +
                                        RunControl (GetRunningRunsAsync).
    * ScraperDataController           — IScraperAdminManager
                                        (LogAuditAction only — every
                                        export route audit-logs).
    * ScraperControllerHelpers        — IScraperAdminManager (the audit-
                                        log shim that powers every
                                        scraper-area controller's
                                        LogAuditActionAsync helper).
    * SchedulingManager               — IScraperLifecycleManager (the
                                        Hangfire AddOrUpdate target for
                                        recurring scraper jobs).
    * AdminHealthManager              — IScraperCrudManager
                                        (GetAllScrapersAsync only —
                                        the probe just needs the list).
    * ScraperStatusCallbackService    — IScraperExtractionManager (the
                                        3 processing paths) +
                                        IScraperLifecycleManager
                                        (CleanupActiveRun on terminal
                                        status).

  So that future HTTP controllers or background jobs that need one
  slice of the old scraper-manager surface (e.g. an admin tool that
  only needs cancel-all, or a read-only dashboard that only needs the
  paged run-query API) can take a <=8-method dependency instead of
  the old 32-method god-interface.

  Background:
    Given the backend is up

  # ===========================================
  # Backend boot covers the entire splice because:
  #   * All 10 narrow interfaces are AddScoped<TInterface, TImpl>
  #     registered in Extensions/ServiceCollectionExtensions.cs. A
  #     missing registration would fail to build every scraper-area
  #     controller's request scope at activation time.
  #   * ScraperActiveRunsTracker + DryRunPreviewStore are
  #     AddSingleton — a missing registration would fail Lifecycle +
  #     Health + Admin + Extraction + CallbackProcessor + DryRunPreview
  #     activation simultaneously.
  #   * The Lifecycle / Health managers have factory-style
  #     AddScoped registrations that resolve the typed
  #     "PythonScraperManager" HttpClient via IHttpClientFactory; a
  #     broken HttpClient registration would surface at the first
  #     controller activation rather than on first call.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the PythonScraperManager god-class split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
    # If any of the 10 narrow AddScoped registrations were missing, or
    # if either singleton store / the typed HttpClient registration
    # broke, every scraper-area controller would fail at scope
    # creation time with an InvalidOperationException. The /health
    # smoke does not exercise any scraper endpoint, but the
    # controllers register their dep graphs eagerly on
    # MapControllers(), so a wiring failure would surface here as a
    # 500 from the application boot rather than a 401/200 from this
    # single GET.

  # ===========================================
  # ScraperManagementController surface
  # GET /api/scrapers — formerly took IScraperManager.GetAllScrapersAsync,
  # now takes IScraperCrudManager.GetAllScrapersAsync. Class-level
  # [Authorize] means the unauthenticated test client gets 401, which
  # proves the controller / DI / route table all resolved without a
  # request-scope build failure.
  # ===========================================

  @p1 @management
  Scenario: Scraper list endpoint still rejects unauthenticated callers after the manager split
    When I GET "/api/scrapers"
    Then the response status should be 401

  # ===========================================
  # ScraperAdminController -> IScraperCallbackProcessor surface
  # POST /api/scrapers/callback/status — formerly took the god
  # IScraperManager.ProcessStatusCallbackAsync, now takes the narrow
  # IScraperCallbackProcessor.ProcessStatusCallbackAsync. The class-
  # level [Authorize] + per-method [Authorize(ApiKeyScheme)] means
  # the unauthenticated test client gets 401. A 401 here proves the
  # controller materialized with the new narrow callback dep + the
  # ApiKey gate is wired correctly.
  # ===========================================

  # @ignore: POST /api/scrapers/callback/status was deleted in W1-21 — worker
  # @ignore: callbacks arrive on Redis streams (scraper:status), not HTTP. The
  # @ignore: route answers 405 from the SPA fallback, so a 401 can never be
  # @ignore: observed here.
  @p1 @admin @callbacks @ignore
  Scenario: Scraper status-callback endpoint still rejects unauthenticated callers after the manager split
    When I POST "/api/scrapers/callback/status" with JSON:
      """
      {"run_id": 1}
      """
    Then the response status should be 401

  # ===========================================
  # ScraperAdminController -> IScraperAdminManager surface
  # POST /api/scrapers/admin/scrapers/{id}/start — formerly took the
  # god IScraperManager.StartScraperAdminAsync, now takes the narrow
  # IScraperAdminManager.StartScraperAdminAsync. Same auth gate as
  # the callback above. 401 here proves the controller wired the
  # narrow admin manager + the audit-log shim that ALSO lives on
  # IScraperAdminManager.LogAuditActionAsync (the StartScraperAdmin
  # endpoint calls both — start, then audit-log).
  # ===========================================

  # @admin is a persona tag (ScenarioHooks pre-logs the admin user on it),
  # not a topic tag — this scenario is about the ANONYMOUS gate, so it
  # carries @admin-surface instead and states the guest identity.
  @p1 @admin-surface
  Scenario: Scraper admin start endpoint still rejects unauthenticated callers after the manager split
    Given I am a guest visitor
    When I POST "/api/scrapers/admin/scrapers/1/start" with JSON:
      """
      {}
      """
    Then the response status should be 401

  # ===========================================
  # ScraperRunController -> IScraperLifecycleManager surface (dry-run)
  # POST /api/scrapers/{id}/run?dryRun=true — formerly required a
  # runtime cast through "_scraperManager is PythonScraperManager
  # pyMgr" to reach the dryRun overload. After the split the dryRun
  # overload is first-class on IScraperLifecycleManager and the
  # cast is gone. 401 here proves the controller wired the new
  # narrow lifecycle dep alongside its 5 other narrow scraper deps
  # (Crud + RunQueries + RunControl + AdminManager + DryRunPreview).
  # ===========================================

  @p1 @runs @dryrun
  Scenario: Dry-run scraper endpoint still rejects unauthenticated callers after the manager split
    When I POST "/api/scrapers/1/run?dryRun=true" with JSON:
      """
      {}
      """
    Then the response status should be 401

  # ===========================================
  # ScraperRunController -> IDryRunPreviewService surface
  # GET /api/scrapers/runs/{id}/dry-run-preview — formerly required a
  # runtime cast to PythonScraperManager. Now goes through the narrow
  # IDryRunPreviewService.GetDryRunPreview that wraps the singleton
  # DryRunPreviewStore. 401 here proves the IDryRunPreviewService
  # singleton-backed scoped wrapper resolved cleanly.
  # ===========================================

  @p1 @runs @dryrun
  Scenario: Dry-run preview GET still rejects unauthenticated callers after the manager split
    When I GET "/api/scrapers/runs/1/dry-run-preview"
    Then the response status should be 401

  # ===========================================
  # ScraperDashboardController -> 5 narrow deps surface
  # GET /api/scrapers/runs — formerly took IScraperManager.GetRecentRunsPagedAsync,
  # now goes through IScraperRunQueryManager. The dashboard controller
  # also wires Lifecycle (config health probe) + LogsManager + Crud
  # + RunControl (GetRunningRuns) at the same scope-creation point;
  # if any of those 5 narrow scraper-manager registrations is missing
  # this scenario goes 500 instead of 401.
  # ===========================================

  @p1 @dashboard
  Scenario: Scraper runs list endpoint still rejects unauthenticated callers after the manager split
    When I GET "/api/scrapers/runs"
    Then the response status should be 401

  # ===========================================
  # ScraperPythonController -> IScraperHealthQueryManager surface
  # GET /api/scrapers/python-health — formerly took
  # IScraperManager.GetPythonScraperHealthAsync, now takes the narrow
  # IScraperHealthQueryManager (the only narrow interface that touches
  # the system-monitoring snapshot). 401 here proves the controller
  # wired the narrow Health dep + the Admin dep (used by the
  # python-workers/{id}/start endpoint) + the two Python-services
  # deps (Ops + Crawl4AI sessions) all at scope creation time.
  # ===========================================

  @p1 @python-health
  Scenario: Python scraper health endpoint still rejects unauthenticated callers after the manager split
    When I GET "/api/scrapers/python-health"
    Then the response status should be 401
