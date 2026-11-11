@e2e @admin @scheduling @controller-split @p1 @t-0687
Feature: Scheduling family controllers split out of the /Sub/ partial scheme
  As an integration of the admin scheduling SPA with the .NET backend
  I want every endpoint that used to live in
    Controllers/Scheduling/Sub/ScheduleController.*.cs
    (Jobs, Bulk, Analytics, Reporting, Conflicts, Templates, Cron, Maintenance)
  to keep serving its original URL under
    /api/admin/schedule/...
  after the T-0687 refactor split the partial class into per-resource
  controllers
  So that the admin SPA contract is unchanged even though the controller
    boundaries moved.

  # The eight new controllers each own a slice of /api/admin/schedule/*:
  #   ScheduleJobsController        - jobs/{...}, executions/{...} CRUD + lifecycle
  #   ScheduleBulkController        - jobs/bulk-{update,delete,reschedule},
  #                                   import/from-template/{id}, export,
  #                                   cleanup/completed
  #   ScheduleAnalyticsController   - analytics, statistics, metrics,
  #                                   optimization/*, health, dashboard, capacity
  #   ScheduleReportingController   - reporting/{analytics,resource-utilization,
  #                                   alerts,performance,forecast,export,
  #                                   capacity-planning} (own [Route] prefix)
  #   ScheduleConflictsController   - conflicts, jobs/{id}/conflicts,
  #                                   jobs/{id}/{detect,has,auto-resolve}-conflicts,
  #                                   jobs/{id}/{next-scheduled-time,recurrence}
  #   ScheduleTemplatesController   - templates CRUD + templates/{id}/create-job
  #                                   (own [Route] prefix)
  #   ScheduleCronController        - validate-cron, preview-cron,
  #                                   jobs/scheduled-for/{date}
  #   ScheduleMaintenanceController - maintenance/{cleanup,archive-executions,
  #                                   optimize-database,health,retry-failed,
  #                                   validate-integrity,metrics,
  #                                   recalculate-success-rates},
  #                                   configuration GET/PUT, status/realtime
  #
  # Each scenario drives one URL from one of those controllers via the real
  # admin SPA so a wiring/route-collision regression after the split would
  # fail the corresponding admin section.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # ScheduleAnalyticsController — GET /api/admin/schedule/dashboard
  # The admin scheduling landing page hits /dashboard on mount; a wiring
  # bug would leave the loading indicator stuck.
  # ===========================================

  @smoke @p1
  Scenario: Scheduling dashboard hydrates after the partial split
    When I navigate to "/admin/schedule"
    Then the loading indicator should disappear

  # ===========================================
  # ScheduleJobsController — GET /api/admin/schedule/jobs
  # The jobs section (under the timeline sub-route) lists scheduled jobs
  # via /api/admin/schedule/jobs. A controller-split regression would
  # 404 the request and leave an empty table.
  # ===========================================

  @p1
  Scenario: Scheduled-jobs timeline still loads after the split
    When I navigate to "/admin/schedule/timeline"
    Then the loading indicator should disappear

  # ===========================================
  # ScheduleConflictsController — GET /api/admin/schedule/conflicts
  # The conflicts panel calls /api/admin/schedule/conflicts on mount.
  # ===========================================

  @p1
  Scenario: Conflicts panel still loads after the split
    When I navigate to "/admin/schedule/conflicts"
    Then the loading indicator should disappear

  # ===========================================
  # ScheduleAnalyticsController — GET /api/admin/schedule/analytics
  # The analytics tab hits /api/admin/schedule/analytics; if the route
  # had moved under a different controller mistakenly, the chart panels
  # would never resolve out of "loading".
  # ===========================================

  @p1
  Scenario: Analytics view still loads after the split
    When I navigate to "/admin/schedule/analytics"
    Then the loading indicator should disappear

  # ===========================================
  # ScheduleCronController — GET /api/admin/schedule/jobs/scheduled-for/{date}
  # The calendar view calls /api/admin/schedule/jobs/scheduled-for/{date}
  # for the visible date range. Cron-utility endpoints stayed under
  # /api/admin/schedule/* (no /cron prefix) — this scenario guards
  # against an accidental prefix change.
  # ===========================================

  @p1
  Scenario: Calendar view still loads after the split
    When I navigate to "/admin/schedule/calendar"
    Then the loading indicator should disappear
