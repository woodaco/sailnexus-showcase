@e2e @admin @scheduling @god-class-split @p1 @t-0688
Feature: ScheduleManager split out of the partial-class /Schedule/ scheme
  As an integration of the admin scheduling SPA with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/ScheduleManager.cs (base) +
    Managers/Concrete/Schedule/ScheduleManager.{Analytics,Configuration,
                                                Conflicts,Dashboard,Health,
                                                JobControl,JobCrud,Maintenance,
                                                Reports,Templates}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-manager behind IScheduleManager into fourteen narrow
  interfaces:
    IScheduleJobCrudManager       (GetScheduledJobs / GetScheduledJob /
                                   CreateScheduledJob / UpdateScheduledJob /
                                   DeleteScheduledJob — overloads for both
                                   domain-model and DTO inputs)
    IScheduleJobQueryManager      (GetScrapers / GetJobsBy{Scraper,DateRange,
                                   Status,Priority,User} / GetRecurringJobs /
                                   GetOverdueJobs)
    IScheduleJobExecutionManager  (GetJobExecutions / GetAllExecutions /
                                   StartJobExecution / CompleteJobExecution /
                                   FailJobExecution / CanRetryJob / RetryJob)
    IScheduleTemplateManager      (Get/Get-one/Create/Update/DeleteTemplate /
                                   CreateJobFromTemplate)
    IScheduleConflictManager      (GetConflicts / GetConflictsForJob /
                                   DetectConflicts / HasConflicts /
                                   ResolveConflict / AutoResolveConflicts)
    IScheduleRecurrenceManager    (GetNextScheduledTime / UpdateRecurrence /
                                   GetJobsScheduledForDate /
                                   ValidateCronExpression / GetNextOccurrences)
    IScheduleAnalyticsManager     (GetAnalytics / GenerateAnalyticsReport /
                                   GetScheduleStatistics / GetPerformanceMetrics /
                                   GetTopPerformingJobs / GetProblemJobs /
                                   GetOptimizationSuggestions /
                                   GetResourceUtilization)
    IScheduleHealthManager        (GetScheduleHealth / GetSystemCapacity /
                                   GetScheduledJobsRequiringAttention /
                                   GetDashboardData)
    IScheduleJobControlManager    (Pause/Resume/Cancel/StopJobExecution /
                                   ClearStaleExecutions / ResetAllStuckJobs /
                                   RecalculateSuccessRates)
    IScheduleBulkManager          (BulkUpdate/Delete/Reschedule /
                                   ImportJobsFromTemplate / ExportSchedule)
    IScheduleOptimizationManager  (OptimizeSchedule / GetSuggestedRescheduling)
    IScheduleConfigurationManager (Get/UpdateSchedulingConfiguration /
                                   GetRealtimeStatus)
    IScheduleMaintenanceManager   (CleanupCompletedJobs / ArchiveOldExecutions /
                                   OptimizeDatabase / CheckScheduleHealth /
                                   RetryFailedJobs / ValidateScheduleIntegrity /
                                   GetMaintenanceMetrics)
    IScheduleReportingManager     (GenerateScheduleAnalytics /
                                   GetResourceUtilizationReport /
                                   GetScheduleAlerts /
                                   GetSystemPerformanceSnapshot /
                                   GenerateScheduleForecast /
                                   ExportScheduleData /
                                   GenerateCapacityPlanningReport)
  So that the eight per-resource controllers (T-0687) — ScheduleJobs,
  ScheduleAnalytics, ScheduleBulk, ScheduleConflicts, ScheduleCron,
  ScheduleMaintenance, ScheduleReporting, ScheduleTemplates — keep
  hitting the same SignalR fan-out, Hangfire enqueue, and DB shape
  behind the narrow manager dependencies that replaced the god
  IScheduleManager. A shared internal static ScheduleMapping helper
  owns the DTO ↔ entity mapping plumbing that every read path needs —
  the equivalent of the AtlasManagerHelpers / ModelLabMapping helpers
  from earlier T-0688 slices. Cross-manager flows that the god class
  did implicitly across its own partials (e.g. ImportJobsFromTemplate
  going through CreateScheduledJob, GetDashboardData stitching CRUD +
  Conflicts + Analytics + Health) are now explicit constructor
  dependencies on the narrow interfaces — same control flow, same
  validation order, same side-effects.

  Background:
    Given I am a guest visitor

  # ===========================================
  # IScheduleJobQueryManager — scrapers listing
  # GET /api/admin/schedule/scrapers — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs's
  # GetScrapersAsync on the god IScheduleManager. Now served by the
  # narrow IScheduleJobQueryManager.GetScrapersAsync on
  # ScheduleJobsController. [Authorize(Roles=AdminOrSuperAdmin)] — a
  # 401 here proves the auth gate survived the split; a 404 would
  # mean the URL moved or the manager registration broke.
  # ===========================================

  @smoke @p1 @scheduling @scrapers
  Scenario: Schedule scrapers listing endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/scrapers"
    Then the response status should be 401

  # ===========================================
  # IScheduleJobCrudManager — filtered job listing
  # GET /api/admin/schedule/jobs — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs's
  # GetScheduledJobsAsync (filtered overload) on the god
  # IScheduleManager. Now served by the narrow
  # IScheduleJobCrudManager.GetScheduledJobsAsync on
  # ScheduleJobsController. The controller also routes priority/
  # scraperId/date-range queries through the IScheduleJobQueryManager
  # — same dispatch logic as before, now across two narrow
  # constructor dependencies.
  # ===========================================

  @p1 @scheduling @jobs
  Scenario: Schedule jobs listing endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/jobs"
    Then the response status should be 401

  # ===========================================
  # IScheduleJobExecutionManager — all-executions listing
  # GET /api/admin/schedule/executions — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs's
  # GetAllExecutionsAsync on the god IScheduleManager. Now served by
  # the narrow IScheduleJobExecutionManager.GetAllExecutionsAsync on
  # ScheduleJobsController. The DbContext query (sorted descending by
  # StartedAt, limited) is identical to the pre-split version.
  # ===========================================

  @p1 @scheduling @executions
  Scenario: Schedule executions listing endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/executions"
    Then the response status should be 401

  # ===========================================
  # IScheduleTemplateManager — templates listing
  # GET /api/admin/schedule/templates — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Templates.cs's
  # GetTemplatesAsync on the god IScheduleManager. Now served by the
  # narrow IScheduleTemplateManager.GetTemplatesAsync on
  # ScheduleTemplatesController. Owns its own GetCurrentUserId helper
  # (via IHttpContextAccessor + IUserService) instead of inheriting
  # one from the god base class — same code, narrower DI.
  # ===========================================

  @p1 @scheduling @templates
  Scenario: Schedule templates listing endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/templates"
    Then the response status should be 401

  # ===========================================
  # IScheduleConflictManager — conflicts listing
  # GET /api/admin/schedule/conflicts — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Conflicts.cs's
  # GetConflictsAsync on the god IScheduleManager. Now served by the
  # narrow IScheduleConflictManager.GetConflictsAsync on
  # ScheduleConflictsController. The controller also depends on
  # IScheduleRecurrenceManager for the recurrence endpoints that
  # share the conflict workflow.
  # ===========================================

  @p1 @scheduling @conflicts
  Scenario: Schedule conflicts listing endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/conflicts"
    Then the response status should be 401

  # ===========================================
  # IScheduleAnalyticsManager — analytics summary
  # GET /api/admin/schedule/analytics — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Analytics.cs's
  # GetAnalyticsAsync on the god IScheduleManager. Now served by the
  # narrow IScheduleAnalyticsManager.GetAnalyticsAsync on
  # ScheduleAnalyticsController.
  # ===========================================

  @p1 @scheduling @analytics
  Scenario: Schedule analytics endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/analytics"
    Then the response status should be 401

  # ===========================================
  # IScheduleHealthManager — dashboard composite
  # GET /api/admin/schedule/dashboard — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Dashboard.cs's
  # GetDashboardDataAsync on the god IScheduleManager. Now served by
  # the narrow IScheduleHealthManager.GetDashboardDataAsync on
  # ScheduleAnalyticsController. This is the cross-cutting endpoint —
  # ScheduleHealthManager takes IScheduleJobCrudManager +
  # IScheduleConflictManager + IScheduleAnalyticsManager as
  # constructor deps so the same composite the god class built across
  # its own partials still works.
  # ===========================================

  @p1 @scheduling @dashboard
  Scenario: Schedule dashboard composite endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/dashboard"
    Then the response status should be 401

  # ===========================================
  # IScheduleOptimizationManager — reschedule suggestions
  # GET /api/admin/schedule/optimization/reschedule-suggestions — formerly
  # served by Managers/Concrete/Schedule/ScheduleManager.Dashboard.cs's
  # GetSuggestedReschedulingAsync on the god IScheduleManager. Now
  # served by the narrow
  # IScheduleOptimizationManager.GetSuggestedReschedulingAsync on
  # ScheduleAnalyticsController.
  # ===========================================

  @p1 @scheduling @optimization
  Scenario: Schedule reschedule-suggestions endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/optimization/reschedule-suggestions"
    Then the response status should be 401

  # ===========================================
  # IScheduleConfigurationManager — realtime status
  # GET /api/admin/schedule/status/realtime — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Configuration.cs's
  # GetRealtimeStatusAsync on the god IScheduleManager. Now served
  # by the narrow IScheduleConfigurationManager.GetRealtimeStatusAsync
  # on ScheduleMaintenanceController. Same ISystemSettingsLiveStore +
  # ISchedulingStrategyService dependencies as before.
  # ===========================================

  @p1 @scheduling @configuration
  Scenario: Schedule realtime status endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/status/realtime"
    Then the response status should be 401

  # ===========================================
  # IScheduleMaintenanceManager — maintenance metrics
  # GET /api/admin/schedule/maintenance/metrics — formerly served by
  # Managers/Concrete/Schedule/ScheduleManager.Health.cs's
  # GetMaintenanceMetricsAsync on the god IScheduleManager. Now
  # served by the narrow
  # IScheduleMaintenanceManager.GetMaintenanceMetricsAsync on
  # ScheduleMaintenanceController. Same IScheduleMaintenanceService
  # delegation for the pure calculation.
  # ===========================================

  @p1 @scheduling @maintenance
  Scenario: Schedule maintenance metrics endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/maintenance/metrics"
    Then the response status should be 401

  # ===========================================
  # IScheduleReportingManager — performance snapshot
  # GET /api/admin/schedule/reporting/performance — formerly served
  # by Managers/Concrete/Schedule/ScheduleManager.Reports.cs's
  # GetSystemPerformanceSnapshotAsync on the god IScheduleManager.
  # Now served by the narrow
  # IScheduleReportingManager.GetSystemPerformanceSnapshotAsync on
  # ScheduleReportingController. Same IScheduleReportingService
  # delegation for the pure calculation.
  # ===========================================

  @p1 @scheduling @reporting
  Scenario: Schedule reporting performance-snapshot endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/reporting/performance"
    Then the response status should be 401

  # ===========================================
  # IScheduleRecurrenceManager — jobs-scheduled-for-date lookup
  # GET /api/admin/schedule/jobs/scheduled-for/{date} — formerly
  # served by Managers/Concrete/Schedule/ScheduleManager.Conflicts.cs's
  # GetJobsScheduledForDateAsync (the "RECURRENCE AND SCHEDULING"
  # section) on the god IScheduleManager. Now served by the narrow
  # IScheduleRecurrenceManager.GetJobsScheduledForDateAsync on
  # ScheduleCronController. Repository-only read, no engine logic.
  # ===========================================

  @p1 @scheduling @cron
  Scenario: Schedule jobs-scheduled-for-date endpoint still requires auth after the god-manager split
    When I GET "/api/admin/schedule/jobs/scheduled-for/2026-05-18"
    Then the response status should be 401
