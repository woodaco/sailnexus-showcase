@e2e @admin @god-class-split @p1 @t-0688
Feature: ConfigurationManager LLM-family split out of the partial-class scheme
  As an integration of the LLM admin SPA with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/ConfigurationManager.cs (god) +
    Managers/Concrete/Configuration/ConfigurationManager.Llm.cs +
    Managers/Concrete/Configuration/ConfigurationManager.LlmServers.cs +
    Managers/Concrete/Configuration/ConfigurationManager.LlmModels.cs +
    Managers/Concrete/Configuration/ConfigurationManager.LlmLogs.cs
  to keep serving its original URL after T-0688 Wave F sub-slice 1 split
  the four LLM partials behind the IConfigurationManager god-interface
  into eight narrow interfaces:
    ILlmConfigurationManager     (4 methods — global LlmConfiguration row)
    ILlmProviderManager          (11 — provider catalog + per-provider models)
    ILlmModelRouteManager        (3  — ModelTypeRoute routing chain)
    ILlmServerManager            (12 — LlmServer pool CRUD + health/metrics)
    ILlmServerModelManager       (7  — per-server model whitelist/blacklist + tuning)
    ILlmRequestLogManager        (11 — per-prompt audit + stats)
    ILlmServerHealthLogManager   (3  — per-server health time-series)
    ILlmUsageRecordManager       (4  — cloud-cost usage tracking)
  So that LlmConfigurationController, LlmProviderController,
  LlmProviderOperationsController, LlmProviderPythonController,
  ModelTypeRouteController, LlmServerController, LlmServerDiscoveryController,
  LlmServerOperationsController, LlmServerModelsController, and
  LlmRequestLogController keep hitting the same DB shape behind their
  narrow manager dependencies — and the LlmServerHealthMonitorService /
  LlmServerBroadcaster / SidebarSystemStatusService background paths
  keep updating the same fields with the same write semantics.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # ILlmConfigurationManager — global LlmConfiguration read
  # GET /api/llmconfiguration — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Llm.cs's
  # GetLlmConfigurationAsync. Now served by the narrow
  # ILlmConfigurationManager.GetLlmConfigurationAsync.
  # ===========================================

  @smoke @p1
  Scenario: LLM configuration page still hydrates after the manager split
    When I navigate to the LLM configuration page
    Then the LLM configuration form should be populated

  # ===========================================
  # ILlmServerManager — pool list
  # GET /api/llmserver — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.LlmServers.cs's
  # GetAllLlmServersAsync. Now served by the narrow
  # ILlmServerManager.GetAllLlmServersAsync.
  # ===========================================

  @smoke @p1
  Scenario: LLM server pool list still renders after the split
    When I navigate to the LLM server admin page
    Then the LLM server list should render

  # ===========================================
  # ILlmServerModelManager — per-server model configs
  # GET /api/llmserver/{id}/models — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.LlmModels.cs's
  # GetServerModelConfigsAsync. Now served by the narrow
  # ILlmServerModelManager.GetServerModelConfigsAsync (with
  # ILlmServerManager.GetLlmServerAsync still gating the 404).
  # ===========================================

  @p1
  Scenario: Per-server model config table still loads after the split
    When I open the model configuration drawer for the first LLM server
    Then the per-server model config table should render

  # ===========================================
  # ILlmProviderManager — provider catalog
  # GET /api/llmprovider — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Llm.cs's
  # GetAllLlmProvidersAsync. Now served by the narrow
  # ILlmProviderManager.GetAllLlmProvidersAsync.
  # ===========================================

  @p1
  Scenario: LLM provider catalog still loads after the split
    When I navigate to the LLM provider admin page
    Then the LLM provider list should render

  # ===========================================
  # ILlmModelRouteManager — routing chain
  # GET /api/modeltyperoute — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.Llm.cs's
  # GetAllModelTypeRoutesAsync. Now served by the narrow
  # ILlmModelRouteManager.GetAllModelTypeRoutesAsync. Updating the chain
  # also rewrites the derived ModelName / EmbeddingModelName /
  # VisionModelName on LlmConfiguration — that side-effect lives in
  # ILlmModelRouteManager and must keep working.
  # ===========================================

  @p1
  Scenario: Model-type routing matrix still renders after the split
    When I navigate to the LLM model routing page
    Then the model routing matrix should render

  # ===========================================
  # ILlmRequestLogManager — per-prompt audit
  # GET /api/llmrequestlog — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.LlmLogs.cs's
  # GetLlmRequestLogsAsync. Now served by the narrow
  # ILlmRequestLogManager.GetLlmRequestLogsAsync. PagedResponse shape
  # preserved byte-for-byte.
  # ===========================================

  @p1
  Scenario: LLM request log explorer still hydrates after the split
    When I navigate to the LLM request log page
    Then the LLM request log table should render

  # ===========================================
  # ILlmRequestLogManager — overall stats
  # GET /api/llmrequestlog/stats — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.LlmLogs.cs's
  # GetLlmOverallStatsAsync (also consumed by
  # SidebarSystemStatusService for the 5-min LLM health badge — that
  # background path now uses ILlmRequestLogManager too). Now served by
  # the narrow ILlmRequestLogManager.GetLlmOverallStatsAsync.
  # ===========================================

  @p1
  Scenario: LLM overall stats card still loads after the split
    When I navigate to the LLM request log page
    Then the LLM overall stats card should be populated

  # ===========================================
  # ILlmServerHealthLogManager — health time-series + cleanup
  # GET /api/llmrequestlog/server-health-history — formerly served by
  # Managers/Concrete/Configuration/ConfigurationManager.LlmLogs.cs's
  # GetServerHealthHistoryAsync. Now served by the narrow
  # ILlmServerHealthLogManager.GetServerHealthHistoryAsync.
  # ===========================================

  # @ignore: the LLM server admin page has no health-history drawer/chart;
  # @ignore: ILlmServerHealthLogManager has no SPA consumer to drive. Re-enable
  # @ignore: when the UI renders the health time-series.
  @p1 @ignore
  Scenario: LLM server health history still loads after the split
    When I navigate to the LLM server admin page
    And I open the health history drawer for the first LLM server
    Then the health history chart should render
