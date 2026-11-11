@e2e @admin @god-class-split @p1 @t-0688
Feature: AdminManager family split out of the /Sub/ partial scheme
  As an integration of the admin dashboard SPA with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/AdminManager.cs +
    Managers/Concrete/Admin/Sub/AdminManager.{Overview,Scrapers,Performance,Stats,Audit}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-manager behind IAdminManager into three narrow interfaces:
    IAdminAnalyticsManager   (Overview / ScraperStatistics / DataQuality /
                              PerformanceMetrics / ScraperPerformance /
                              VolumeStats / AllScraperRuns)
    IAdminAuditManager       (AuditLogs / AuditStatistics /
                              ExportAuditLogsCsv / CleanupOldAuditLogs)
    IAdminAuditWriter        (LogAdminAction — single-method writer used by
                              AuthController, AuthOAuthController,
                              UserController, ManagedLlmInstanceController,
                              AdminDatabaseResetManager)
  So that AdminAnalyticsController and AdminAuditController (single flat
  controllers, no partials) keep hitting the same DB shape behind their
  narrow manager dependencies, and the seven LogAdminActionAsync call
  sites keep recording the same audit-trail entries with the same
  (UserId / Action / EntityType) shape that powers the audit UI.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IAdminAnalyticsManager — overview card
  # GET /api/admin/analytics/overview — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Overview.cs's GetOverviewAsync
  # on the god IAdminManager. Now served by the narrow
  # IAdminAnalyticsManager.GetOverviewAsync. Class-level
  # [Authorize(Roles=AdminOrSuperAdmin)]; a 401 here would mean the auth
  # gate was lost on the split, a 404 would mean the URL moved.
  # ===========================================

  @smoke @p1
  Scenario: Admin analytics overview still hydrates after the manager split
    When I navigate to the admin analytics dashboard
    Then the analytics overview card should be populated

  # ===========================================
  # IAdminAnalyticsManager — scraper statistics
  # GET /api/admin/analytics/scrapers — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Scrapers.cs's
  # GetScraperStatisticsAsync. Now served by the narrow
  # IAdminAnalyticsManager.GetScraperStatisticsAsync.
  # ===========================================

  @p1
  Scenario: Admin scraper statistics table still loads after the split
    When I navigate to the admin analytics dashboard
    Then the scraper statistics table should render

  # ===========================================
  # IAdminAnalyticsManager — data quality breakdown
  # GET /api/admin/analytics/quality — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Scrapers.cs's
  # GetDataQualityAsync (yes — co-resident with statistics in the old
  # split). Now served by the narrow
  # IAdminAnalyticsManager.GetDataQualityAsync.
  # ===========================================

  @p1
  Scenario: Admin data-quality breakdown still renders after the split
    When I navigate to the admin analytics dashboard
    Then the data quality breakdown should be visible

  # ===========================================
  # IAdminAnalyticsManager — performance metrics
  # GET /api/admin/analytics/performance — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Performance.cs's
  # GetPerformanceMetricsAsync. Now served by the narrow
  # IAdminAnalyticsManager.GetPerformanceMetricsAsync.
  # ===========================================

  @p1
  Scenario: Admin performance-metrics panel still loads after the split
    When I navigate to the admin analytics dashboard
    Then the performance metrics panel should be visible

  # ===========================================
  # IAdminAnalyticsManager — volume stats
  # GET /api/admin/analytics/volume-stats — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Stats.cs's
  # GetVolumeStatsAsync. Now served by the narrow
  # IAdminAnalyticsManager.GetVolumeStatsAsync.
  # ===========================================

  @p1
  Scenario: Volume-stats chart still receives 7-day data after the split
    When I navigate to the admin analytics dashboard
    Then the data volume chart should display 7 days

  # ===========================================
  # IAdminAnalyticsManager — paged scraper runs
  # GET /api/admin/analytics/scraper-runs — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Stats.cs's
  # GetAllScraperRunsAsync. Now served by the narrow
  # IAdminAnalyticsManager.GetAllScraperRunsAsync (PagedResult shape
  # preserved byte-for-byte per T-0276).
  # ===========================================

  @p1
  Scenario: Paged scraper-run history still renders after the split
    When I navigate to the admin analytics dashboard
    Then the scraper run history should render

  # ===========================================
  # IAdminAuditManager — paged audit log read
  # GET /api/admin/audit — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Performance.cs's
  # GetAuditLogsAsync (yes — co-resident with PerformanceMetrics in the
  # old split). Now served by the narrow
  # IAdminAuditManager.GetAuditLogsAsync.
  # ===========================================

  @p1
  Scenario: Admin audit log page still hydrates after the split
    When I navigate to the admin audit log page
    Then the audit log table should render

  # ===========================================
  # IAdminAuditManager — audit statistics
  # GET /api/admin/audit/statistics — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Performance.cs's
  # GetAuditStatisticsAsync. Now served by the narrow
  # IAdminAuditManager.GetAuditStatisticsAsync.
  # ===========================================

  @p1
  Scenario: Audit statistics widget still loads after the split
    When I navigate to the admin audit log page
    Then the audit statistics widget should be visible

  # ===========================================
  # IAdminAuditWriter — single-method write path
  # Every admin write that records an audit-trail entry (login, logout,
  # role change, password reset, OAuth link/unlink, user CRUD, managed-LLM
  # lifecycle, destructive DB reset) goes through
  # IAdminAuditWriter.LogAdminActionAsync — formerly served by
  # Managers/Concrete/Admin/Sub/AdminManager.Audit.cs's
  # LogAdminActionAsync on the god interface. Verified end-to-end by
  # executing a guaranteed-auditable action and reading it back via
  # /api/admin/audit.
  # ===========================================

  @smoke @p1
  Scenario: Admin write actions still record audit-trail entries after the split
    When I trigger an audited admin action
    And I navigate to the admin audit log page
    Then the most recent audit entry should reflect that action
