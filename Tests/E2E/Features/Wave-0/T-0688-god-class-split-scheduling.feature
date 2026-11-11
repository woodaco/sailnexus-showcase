@e2e @admin @scheduling @god-class-split @p1 @t-0688
Feature: ScheduleBackgroundJobService split out of the /Sub/ partial scheme
  As an integration of the admin scheduling SPA with the .NET backend
  I want every UI surface that exercises what used to be the partial-class
    Services/Scheduling/ScheduleBackgroundJobService.cs +
    Services/Scheduling/Sub/ScheduleBackgroundJobService.{Enqueue,CancelAndStatus,Listings,Maintenance}.cs
  to keep returning the same shape after the T-0688 refactor split the
  one god-service behind IScheduleBackgroundJobService into four narrow
  interfaces:
    IBackgroundJobEnqueuer     (EnqueueJobAsync / ScheduleJobAsync /
                                ScheduleRecurringJobAsync — consumed by
                                ScheduleService when the admin creates,
                                reschedules, or re-enqueues a job)
    IBackgroundJobCanceller    (CancelJobAsync / CancelRecurringJobAsync /
                                GetJobStatusAsync — consumed by
                                ScheduleService when the admin cancels a
                                job or polls its status)
    IBackgroundJobReader       (GetScheduledJobsAsync / GetRecurringJobsAsync /
                                GetJobStatisticsAsync — read-side queries
                                that back the timeline + analytics tabs)
    IBackgroundJobMaintenance  (RetryFailedJobAsync / CleanupOldJobsAsync /
                                EnrichPendingBoatsAsync — consumed by
                                SystemJobExecutorService for the
                                OldJobCleanup + BatchEnrichment system
                                jobs the maintenance tab dispatches)
  So that the admin SPA contract is unchanged even though
    ScheduleService now takes (IBackgroundJobEnqueuer +
    IBackgroundJobCanceller) instead of the old god-interface, and
    SystemJobExecutorService resolves IBackgroundJobMaintenance instead.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IBackgroundJobReader — GET /api/admin/schedule/jobs
  # The timeline tab calls /api/admin/schedule/jobs on mount, which goes
  # through ScheduleService → IBackgroundJobReader.GetScheduledJobsAsync
  # (previously ScheduleBackgroundJobService.Listings.cs). A regression
  # in the reader split would leave the timeline table stuck in
  # "loading".
  # ===========================================

  @smoke @p1
  Scenario: Schedule timeline still hydrates after the background-job-service split
    When I navigate to "/admin/schedule/timeline"
    Then the loading indicator should disappear

  # ===========================================
  # IBackgroundJobReader — GET /api/admin/schedule/analytics
  # The analytics tab calls /api/admin/schedule/analytics which composes
  # IBackgroundJobReader.GetJobStatisticsAsync (previously
  # ScheduleBackgroundJobService.Maintenance.cs). A regression in the
  # reader split would leave the analytics charts stuck on a spinner.
  # ===========================================

  @p1
  Scenario: Schedule analytics charts still hydrate after the background-job-service split
    When I navigate to "/admin/schedule/analytics"
    Then the loading indicator should disappear

  # ===========================================
  # IBackgroundJobEnqueuer / IBackgroundJobCanceller — the schedule
  # landing page hits /api/admin/schedule/dashboard which surfaces the
  # writer-side capabilities (recently-created and recently-cancelled
  # job counts). ScheduleService composes these via the new narrow
  # enqueuer + canceller interfaces. A wiring regression in either
  # narrow impl would either 500 the dashboard call or leave its
  # writer-side widgets empty.
  # ===========================================

  @p1
  Scenario: Schedule dashboard still hydrates after the background-job-service split
    When I navigate to "/admin/schedule"
    Then the loading indicator should disappear

  # ===========================================
  # IBackgroundJobMaintenance — GET /api/admin/schedule/maintenance/*
  # The maintenance tab calls the maintenance group of endpoints (cleanup,
  # retry-failed, health, metrics) which run through SystemJobExecutorService
  # → IBackgroundJobMaintenance (previously
  # ScheduleBackgroundJobService.Maintenance.cs). A regression in the
  # maintenance split would leave the panel stuck on a spinner or fail
  # the retention-cleanup / batch-enrichment toggle.
  # ===========================================

  @p1
  Scenario: Schedule maintenance panel still hydrates after the background-job-service split
    When I navigate to "/admin/schedule/maintenance"
    Then the loading indicator should disappear
