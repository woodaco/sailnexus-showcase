@e2e @modellab @god-class-split @p1 @t-0688
Feature: ModelLab service family split out of the /Sub/ partial scheme
  As an integration of the admin Model Lab UI with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/ModelLab/ModelLabService.cs +
    Services/ModelLab/Sub/ModelLabService.{Runs,Batches,Callback,Sources}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-service behind IModelLabService into four narrow interfaces:
    IModelLabRunService       (StartRun / Get / List / Leaderboard / Cancel)
    IModelLabBatchService     (StartBatch / GetBatch)
    IModelLabSourceService    (ListCaptures / ListFixtures / ListModels /
                               GetCaptureHtml / ResolveSource)
    IModelLabCallbackService  (ApplyReportCallback — Python → .NET)
  So that ModelLabController (single flat controller, no partial) keeps
  hitting the same Python pipeline and DB shape behind the four narrow
  service dependencies that replaced the god IModelLabService.

  Background:
    Given I am logged in as an admin

  # ===========================================
  # IModelLabRunService — list runs
  # GET /api/model-lab/runs — formerly served by
  # Services/ModelLab/Sub/ModelLabService.Runs.cs's ListRunsAsync on the
  # god IModelLabService. Now served by the narrow
  # IModelLabRunService.ListRunsAsync. Class-level [Authorize] + per-method
  # [Authorize(Roles=AdminOrSuperAdmin)]; a 401 here would mean the auth
  # gate was lost, a 404 would mean the URL moved.
  # An empty PagedResult is a valid 200 — the e2e fixture is not required
  # to seed Model Lab runs.
  # ===========================================

  @smoke @p1 @modellab @runs
  Scenario: Model Lab run-list endpoint still responds after the god-service split
    When I GET "/api/model-lab/runs"
    Then the response status should be 200

  # ===========================================
  # IModelLabRunService — leaderboard
  # GET /api/model-lab/leaderboard — formerly served by
  # Services/ModelLab/Sub/ModelLabService.Runs.cs's GetLeaderboardAsync on
  # the god IModelLabService. Now served by the narrow
  # IModelLabRunService.GetLeaderboardAsync. Admin-only.
  # ===========================================

  @p1 @modellab @runs
  Scenario: Model Lab leaderboard endpoint still responds after the god-service split
    When I GET "/api/model-lab/leaderboard"
    Then the response status should be 200

  # ===========================================
  # IModelLabSourceService — capture listing
  # GET /api/model-lab/sources/captures — formerly served by
  # Services/ModelLab/Sub/ModelLabService.Sources.cs's
  # ListCaptureSourcesAsync on the god IModelLabService. Now served by
  # the narrow IModelLabSourceService.ListCaptureSourcesAsync. Admin-only.
  # ===========================================

  @p1 @modellab @sources
  Scenario: Model Lab capture sources endpoint still responds after the god-service split
    When I GET "/api/model-lab/sources/captures"
    Then the response status should be 200

  # ===========================================
  # IModelLabSourceService — fixture listing
  # GET /api/model-lab/sources/fixtures — formerly served by
  # Services/ModelLab/Sub/ModelLabService.Sources.cs's
  # ListFixtureSourcesAsync on the god IModelLabService. Now served by
  # the narrow IModelLabSourceService.ListFixtureSourcesAsync. Admin-only.
  # The Python /api/v1/fixtures/list call returns an empty list on
  # failure rather than throwing, so a 200 is the expected response even
  # if the Python worker can't be reached in the e2e fixture.
  # ===========================================

  @p1 @modellab @sources
  Scenario: Model Lab fixture sources endpoint still responds after the god-service split
    When I GET "/api/model-lab/sources/fixtures"
    Then the response status should be 200

  # ===========================================
  # IModelLabSourceService — model options listing
  # GET /api/model-lab/models — formerly served by
  # Services/ModelLab/Sub/ModelLabService.Sources.cs's
  # ListModelOptionsAsync on the god IModelLabService. Now served by
  # the narrow IModelLabSourceService.ListModelOptionsAsync. Admin-only.
  # Empty PagedResult is valid (no enabled providers / servers in the
  # e2e fixture is acceptable); a 404 would mean the URL moved.
  # ===========================================

  @p1 @modellab @sources
  Scenario: Model Lab model-options endpoint still responds after the god-service split
    When I GET "/api/model-lab/models"
    Then the response status should be 200
