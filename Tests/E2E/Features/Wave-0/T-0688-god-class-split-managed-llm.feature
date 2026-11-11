@e2e @managed-llm @god-class-split @p1 @t-0688
Feature: Managed LLM trio split out of the /Sub/ and /DockerSub/ partial scheme
  As an integration of the managed-LLM Docker pipeline with the .NET backend
  I want every code path that used to be served by the partial-class trio
    Services/Llm/Managed/ManagedLlmOrchestrator.cs +
    Services/Llm/Managed/Sub/ManagedLlmOrchestrator.{Crud,Delete,Lifecycle,
                                                     Routing,Utils}.cs
    Services/Llm/Managed/ModelFileManager.cs +
    Services/Llm/Managed/Sub/ModelFileManager.{Download,PushAndQuantize,
                                               RefreshAndReconcile}.cs
    Services/Llm/Managed/DockerRuntime.cs +
    Services/Llm/Managed/DockerSub/DockerRuntime.{Containers,LogsAndJobs,
                                                  Setup}.cs
  to keep working after the T-0688 wave-0 split replaced the three god-
  services behind IManagedLlmOrchestrator (10 methods), IModelFileManager
  (8 methods), and IDockerRuntime (17 methods) with eleven narrow
  interfaces:

  ManagedLlmOrchestrator → 4 narrow + ManagedLlmHelpers static +
                           ManagedLlmOrchestratorShared internal helpers +
                           ManagedLlmLaunchArgs static +
                           ManagedLlmLocks process-wide gate map
    IManagedLlmInstanceManager (CreateAsync, UpdateAsync — DB row +
                                companion LlmServer + LlmServerModelConfig
                                wiring; AdditionalArgs whitelist validation
                                at submission)
    IManagedLlmLifecycle       (StartAsync, StopAsync, RestartAsync,
                                DeleteAsync — per-instance semaphore +
                                Docker spawn/teardown + readiness probe +
                                Python reload webhook + AdminAudit row)
    IManagedLlmKeyManager      (RotateApiKeyAsync — two-phase lock then
                                restart, fires Python reload webhook)
    IManagedLlmHealthProbe     (ProbeReadyOnceAsync, MarkInstanceRequestAsync,
                                GetHealthSummaryAsync — HTTP probe of
                                /v1/models, cache stamp for idle reaper,
                                cheap DB roll-up for the sidebar)

  ModelFileManager → 3 narrow + ModelFileDownloadEngine helper +
                     ModelFilePresenceHelpers static +
                     ModelFileSharedState semaphores
    IModelFileDownloader       (DownloadFromCatalogAsync, DownloadFromUrlAsync,
                                CancelDownloadAsync — SHA256 verify, resume
                                from .part, stall watchdog, SSRF guard on
                                every redirect hop)
    IModelFileLifecycle        (QuantizeAsync, PushModelToEngineAsync,
                                DeleteAsync — llama-quantize container job,
                                busybox volume seed, ModelFileEnginePresence
                                upsert, cascade refusal when an instance
                                still references the file)
    IModelFileMaintenance      (RefreshFromDiskAsync,
                                ReconcileDownloadingStateAsync — startup
                                reconcile of stuck Downloading rows
                                whose bytes are already on disk)

  DockerRuntime → 4 narrow + DockerEngineClient holder + DockerImageTag
                  static helper, with IDockerRuntimeFactory upgraded to
                  return narrow handles (GetSetupAsync /
                  GetContainerLifecycleAsync / GetContainerInventoryAsync /
                  GetLogsAndJobsAsync) per engine
    IDockerSetup                (IsAvailableAsync, EnsureNetworkAsync,
                                 EnsureVolumeAsync, PullImageAsync,
                                 ImageExistsLocallyAsync,
                                 HasNvidiaRuntimeAsync,
                                 GetHostMemoryBytesAsync)
    IDockerContainerLifecycle   (CreateContainerAsync, StartAsync,
                                 StopAsync, RestartAsync, RemoveAsync)
    IDockerContainerInventory   (InspectAsync, ListManagedAsync,
                                 ListAllAsync, ListSailNexusAsync,
                                 SampleStatsAsync)
    IDockerLogsAndJobs          (StreamLogsAsync, RunQuantizationJobAsync,
                                 UploadFileToVolumeAsync)

  Every caller has been migrated to the narrowest interface it actually
  needs:
    - ManagedLlmInstanceController takes 4 narrow managed-LLM deps + 2
      narrow Docker deps (Setup for IsAvailable probe, LogsAndJobs for
      SSE log stream) — was previously the god orchestrator + god
      Docker runtime.
    - ManagedLlmEnsureRunningController takes IManagedLlmLifecycle only.
    - ManagedLlmTouchController takes IManagedLlmHealthProbe only.
    - LlmModelFileController takes all 3 narrow model-file deps.
    - SystemContainersController takes IDockerContainerInventory +
      IDockerContainerLifecycle + IDockerLogsAndJobs (no Setup needed —
      reachability is implicit in ListSailNexusAsync).
    - DockerEngineController takes IDockerRuntimeFactory (for
      InvalidateCache on engine update) + IEngineProbeJob.
    - SidebarSystemStatusService takes IManagedLlmHealthProbe only.
    - SystemMetricsProvider takes IDockerSetup + IDockerContainerInventory.
    - ManagedLlmAutoStartHostedService takes IDockerSetup +
      IManagedLlmLifecycle + IModelFileDownloader + IModelFileMaintenance.
    - ManagedLlmReconcilerHostedService takes IDockerSetup +
      IDockerContainerInventory + IDockerContainerLifecycle +
      IDockerRuntimeFactory (per-engine routing) + IManagedLlmLifecycle
      (recovery) + IManagedLlmHealthProbe (adoption HTTP probe).
    - ManagedLlmIdleReaperHostedService resolves IManagedLlmLifecycle
      from the per-sweep scope.
    - GpuProber takes IDockerRuntimeFactory and pulls all 4 narrow
      handles per probe.
    - EngineProbeJob takes IDockerRuntimeFactory.GetSetupAsync.
    - E2ELlmBootstrapHostedService takes IManagedLlmInstanceManager +
      IManagedLlmLifecycle (and IDockerContainerInventory for the
      stale-container probe).
    - ConfigurationManager takes IManagedLlmLifecycle? (optional —
      tests/seeders don't need container lifecycle).
    - Seeders use ManagedLlmHelpers.GenerateApiKey /
      BuildManagedRoutingUrl (was ManagedLlmOrchestrator.*).
    - Reconciler uses ManagedLlmHelpers.ComputeConfigFingerprint /
      ConfigFingerprintLabel (was ManagedLlmOrchestrator.*).
    - Idle reaper uses ManagedLlmHelpers.LastRequestCacheKey (was
      ManagedLlmOrchestrator.*).
    - GpuProber + reconciler use DockerEngineClient.ManagedLabel /
      InstanceIdLabel (was DockerRuntime.*).

  The original god-interfaces (IManagedLlmOrchestrator, IModelFileManager,
  IDockerRuntime), god-classes (ManagedLlmOrchestrator, ModelFileManager,
  DockerRuntime), Services/Llm/Managed/Sub/ and DockerSub/ directories
  with their 8 partial files are deleted.

  Cross-class dependency map — ManagedLlmLifecycle depends on
  IManagedLlmHealthProbe (readiness probe during spawn) and the
  IDockerRuntimeFactory for per-engine Setup + ContainerLifecycle.
  ManagedLlmKeyManager depends on IManagedLlmLifecycle (RotateApiKey
  calls Restart). ModelFileLifecycle depends on IModelFileDownloader
  (DeleteAsync cancels an in-flight download). ModelFileMaintenance
  and ModelFileDownloader share a ModelFileDownloadEngine helper for
  the SHA-verify path. DockerLogsAndJobs depends on IDockerSetup
  (UploadFileToVolume needs EnsureVolume + PullImage; RunQuantizationJob
  needs PullImage).

  Background:
    Given the backend is up

  # ===========================================
  # Smoke — backend boots after the trio split. If any of the eleven new
  # AddSingleton registrations were missing, or if any of the cross-class
  # dependencies couldn't resolve (Lifecycle→HealthProbe, KeyManager→
  # Lifecycle, ModelFileLifecycle→Downloader, etc.), the DI container
  # would fail to build at startup and the healthcheck would never
  # return 200. This single smoke covers the entire splice because every
  # narrow service is wired into either a controller, a hosted service,
  # or a sibling service at boot.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the managed-LLM god-class trio split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
