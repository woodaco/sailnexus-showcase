@e2e @configuration @god-class-split @p1 @t-0688
Feature: ConfigurationManager Config-family split out of the partial-class god-class
  As an integration of the admin Configuration SPA with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/ConfigurationManager.cs +
    Managers/Concrete/Configuration/ConfigurationManager.{AntiBot,Export,Import,Reliability,SystemSettings,Tooling}.cs
  to keep serving its original URL after the T-0688 Wave F sub-slice 2
  refactor split the one god-manager behind IConfigurationManager into ten
  narrow interfaces (LLM-family methods are owned by the sibling sub-slice 1):
    IToolCallingConfigurationManager           (3 — Get/Update/Reset of ToolCallingConfiguration)
    IImageProcessingConfigurationManager       (4 — Get/GetSafe/Update/Reset of ImageProcessingConfiguration)
    IAntiBotConfigurationManager               (9 — Get/GetSafe/Update/Reset of AntiBotConfiguration + 5 DomainStrategyCache ops)
    IScrapingBehaviorConfigurationManager      (4 — Get/GetSafe/Update/Reset of ScrapingBehaviorConfiguration)
    IScraperServiceConfigurationManager        (3 — Get/Update/Reset of ScraperServiceConfiguration)
    IServiceUrlConfigurationManager            (3 — Get/Update/Reset of ServiceUrlConfiguration)
    IProxyProviderConfigurationManager         (13 — ProxyProviderConfigurations CRUD + metrics + defaults)
    IReliabilityConfigurationManager           (9 — QualityThresholds + Resilience CRUD + readonly StartupRetry / Qdrant / ConfigPolling)
    ISystemSettingsManager                     (10 — SystemSettings CRUD + history + rollback + compare + stable-mark + cache invalidate)
    IConfigurationImportExportManager          (3 — Export / Import / ValidateImport)
  plus a shared IPythonConfigReloadNotifier extracted from the former
  NotifyPythonServiceConfigReloadAsync method (~15 callers across the
  Config + LLM partials + Schedule + ManagedLlmReconciler +
  ManagedLlmOrchestratorShared all routed through this).
  So that every controller in Controllers/Configuration takes only the
  narrow slice it actually uses (AntiBotConfigurationController takes
  IAntiBotConfigurationManager, SystemSettingsController takes
  ISystemSettingsManager, etc.), and the same configuration rows are
  read / written / hot-reloaded into Python with byte-identical behavior.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IToolCallingConfigurationManager — get/update/reset
  # GET /api/toolcallingconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Tooling.cs's
  # GetToolCallingConfigurationAsync on the god IConfigurationManager.
  # Now served by the narrow IToolCallingConfigurationManager.
  # The Python ToolCallingPlanner.start_up() also reads this row via the
  # /python bootstrap endpoint, so a regression here would silently
  # disable the entire LLM tool-routing layer.
  # ===========================================

  @smoke @p1
  Scenario: Tool calling configuration page still hydrates after the split
    When I navigate to the tool calling configuration admin page
    Then the tool calling configuration form should be populated

  # ===========================================
  # IImageProcessingConfigurationManager — get/update/reset
  # GET /api/imageprocessingconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Tooling.cs's
  # GetImageProcessingConfigurationAsync. Now served by the narrow
  # IImageProcessingConfigurationManager. The Safe variant is used by
  # Python on the enrichment path as a fallback when the DB is briefly
  # unreachable.
  # ===========================================

  @p1
  Scenario: Image processing configuration page still hydrates after the split
    When I navigate to the image processing configuration admin page
    Then the image processing configuration form should be populated

  # ===========================================
  # IAntiBotConfigurationManager — get/update/reset + domain strategies
  # GET /api/antibotconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.AntiBot.cs's
  # GetAntiBotConfigurationAsync. The domain strategy table
  # (DomainStrategyCaches) lives on the same narrow manager because the
  # per-domain learner state is conceptually part of the anti-bot
  # subsystem — the learner stores its outcomes via UpsertDomainStrategyAsync
  # and the admin UI surfaces overrides via SetDomainPolicyAsync.
  # ===========================================

  @smoke @p1
  Scenario: Anti-bot configuration page still hydrates after the split
    # No admin page hydrates from /api/antibotconfiguration (the anti-bot
    # dashboard reads /api/anti-bot/status), so the narrow manager is
    # probed at its HTTP surface.
    When I GET "/api/antibotconfiguration"
    Then the response status should be 200
    And the response body should include a "defaultFetchStrategy" field

  @p1
  Scenario: Anti-bot domain strategies table still loads after the split
    # Domain strategies are served to the Python worker under the ApiKey
    # scheme (no admin page renders them).
    When I GET "/api/antibotconfiguration/domain-strategies" with the worker API key
    Then the response status should be 200

  # ===========================================
  # IScrapingBehaviorConfigurationManager — get/update/reset
  # GET /api/scrapingbehaviorconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.AntiBot.cs's
  # GetScrapingBehaviorConfigurationAsync. Drives PageNavigator timeouts
  # and the request-delay rate-limiter on the Python side.
  # ===========================================

  @p1
  Scenario: Scraping behavior configuration page still hydrates after the split
    When I navigate to the scraping behavior configuration admin page
    Then the scraping behavior configuration form should be populated

  # ===========================================
  # IScraperServiceConfigurationManager — get/update/reset
  # GET /api/scraperserviceconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.AntiBot.cs's
  # GetScraperServiceConfigurationAsync. Python service URL / port /
  # per-scraper page caps live here.
  # ===========================================

  @p1
  Scenario: Scraper service configuration page still hydrates after the split
    When I navigate to the scraper service configuration admin page
    Then the scraper service configuration form should be populated

  # ===========================================
  # IServiceUrlConfigurationManager — get/update/reset
  # GET /api/serviceurlconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.AntiBot.cs's
  # GetServiceUrlConfigurationAsync. Qdrant / FlareSolverr / Redis
  # URL routing + enable flags.
  # ===========================================

  @p1
  Scenario: Service URL configuration page still hydrates after the split
    When I navigate to the service url configuration admin page
    Then the service url configuration form should be populated

  # ===========================================
  # IProxyProviderConfigurationManager — full CRUD + metrics + defaults
  # GET /api/proxyproviderconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.AntiBot.cs's
  # GetAllProxyProvidersAsync. Credentials are NOT persisted — they come
  # from IConfiguration (.env via CredentialsConfigKey path) and are
  # projected onto the returned entity by LoadProxyProviderCredentials.
  # ===========================================

  @p1
  Scenario: Proxy provider configuration page still lists providers after the split
    When I navigate to the proxy provider configuration admin page
    Then the proxy provider list should render

  # ===========================================
  # IReliabilityConfigurationManager — quality thresholds + resilience CRUD
  # GET /api/qualitythresholdsconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Reliability.cs's
  # GetQualityThresholdsConfigurationAsync. Drives extraction acceptance
  # thresholds on the Python side. Resilience (Polly retry / circuit
  # breaker), StartupRetry, Qdrant, and ConfigPolling configs all live on
  # the same narrow manager because they're conceptually the cross-cutting
  # reliability surface — but only QualityThresholds + Resilience have
  # full CRUD; the other three are readonly seeders.
  # ===========================================

  @p1
  Scenario: Quality thresholds configuration page still hydrates after the split
    When I navigate to the quality thresholds configuration admin page
    Then the quality thresholds configuration form should be populated

  @p1
  Scenario: Resilience configuration page still hydrates after the split
    When I navigate to the resilience configuration admin page
    Then the resilience configuration form should be populated

  # ===========================================
  # ISystemSettingsManager — settings + history + rollback + compare
  # GET /api/systemsettings — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.SystemSettings.cs's
  # GetSystemSettingsAsync. Every Update creates a versioned history
  # entry; ISystemSettingsLiveStore mirrors the row in-process so the
  # scraper concurrency-gate and Polly policies react synchronously
  # before the update returns to the controller.
  # ===========================================

  @smoke @p1
  Scenario: System settings page still hydrates after the split
    When I navigate to the system settings admin page
    Then the system settings form should be populated

  @p1
  Scenario: System settings history page still hydrates after the split
    # The SPA has no settings-history page (apiService exposes the calls,
    # nothing renders them), so the paged history is probed directly.
    When I GET "/api/systemsettings/history?page=1&pageSize=10"
    Then the response status should be 200
    And the response body should be a JSON array (possibly empty)

  # ===========================================
  # IConfigurationImportExportManager — export + import + validate
  # GET /api/configuration/export — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Export.cs's
  # ExportConfigurationAsync. The new narrow manager pulls each section
  # through its own narrow manager (LLM via sibling sub-slice 1's
  # ILlmConfigurationManager, every Config-family section via this
  # slice's narrow managers) rather than re-implementing the read/write
  # path. Import goes through the same Update* methods so the Python
  # reload webhook fires once per imported section, just like a one-
  # section admin edit.
  # ===========================================

  @p1
  Scenario: Configuration export still produces a portable payload after the split
    When I trigger a configuration export from the admin panel
    Then the export download should include every supported section

  # ===========================================
  # IPythonConfigReloadNotifier — fire-and-forget hot-reload webhook
  # Every Config-family write that mutates the persisted snapshot fires
  # this notifier so the Python service's ConfigLoader hot-reloads its
  # in-memory cache rather than waiting up to 60s for its next poll.
  # Verified end-to-end by writing to a config row through the SPA and
  # observing the matching Python WARN/INFO line for the reload webhook
  # (when Python is reachable) or the "skipping reload webhook" line
  # (when Python is still booting). The legacy code path lived inside
  # the ConfigurationManager partial class; T-0688 extracted it into a
  # standalone notifier so the narrow Config-family managers, the
  # narrow LLM-family managers (sibling sub-slice 1), the ScheduleConfigurationManager,
  # the ManagedLlmReconcilerHostedService, and the ManagedLlmOrchestratorShared
  # all depend on the same notifier instead of the god interface.
  # ===========================================

  # @ignore: IPythonConfigReloadNotifier fires (or logs the skip) as a
  # @ignore: fire-and-forget side effect of the update; its only observable is a
  # @ignore: backend log line, which an E2E scenario cannot read. Covered by the
  # @ignore: notifier's unit tests.
  @p1 @ignore
  Scenario: Updating system settings still triggers the Python config reload webhook
    When I update the system settings via the admin form
    Then the Python config reload webhook should be fired or skipped with the standard log line
