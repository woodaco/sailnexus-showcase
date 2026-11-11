@e2e @atlas @god-class-split @p1 @t-0688
Feature: Atlas manager family split out of the /Sub/ partial scheme
  As an integration of the Atlas (sailing-encyclopedia) frontend with the
  .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/Atlas/AtlasManager.cs +
    Managers/Concrete/Atlas/Sub/AtlasManager.{Entries,Glossary,History,
                                              PillarsAndTopics,Progress,
                                              Quizzes}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-manager behind IAtlasManager into six narrow interfaces:
    IAtlasPillarManager    (GetPillars / GetPillarBySlug / GetTopics)
    IAtlasEntryManager     (GetEntriesByPillar / GetAllEntriesForConstellation /
                            GetEntryBySlug / GetEntriesForBoat)
    IAtlasGlossaryManager  (GetGlossary / RecordGlossaryHover)
    IAtlasProgressManager  (MarkRead / ToggleBookmark)
    IAtlasQuizManager      (GetQuiz / GradeQuiz)
    IAtlasHistoryManager   (GetHistoryAtlasData / GetUserProgress /
                            RecordLabCompletion / RecordPortDock /
                            RecordVoyageExplore)
  So that AtlasController (single flat controller, no partial) keeps
  hitting the same SignalR fan-out and DB shape behind the six narrow
  manager dependencies that replaced the god IAtlasManager. A shared
  internal IAtlasProgressionWriter owns the streak / rank / pillar-
  rollup plumbing that every write path needs — the equivalent of the
  IModelLabMapping / SecurityEventStore helpers from earlier T-0688
  slices.

  Background:
    Given I am a guest visitor

  # ===========================================
  # IAtlasPillarManager — pillar listing
  # GET /api/atlas/pillars — formerly served by
  # Managers/Concrete/Atlas/Sub/AtlasManager.PillarsAndTopics.cs's
  # GetPillarsAsync on the god IAtlasManager. Now served by the narrow
  # IAtlasPillarManager.GetPillarsAsync. AllowAnonymous — atlas browsing
  # works without an account. A 401 here would mean the auth gate was
  # accidentally tightened during the split; a 404 would mean the URL
  # moved.
  # ===========================================

  @smoke @p1 @atlas @pillars
  Scenario: Atlas pillars listing endpoint still responds after the god-manager split
    When I GET "/api/atlas/pillars"
    Then the response status should be 200

  # ===========================================
  # IAtlasEntryManager — constellation graph projection
  # GET /api/atlas/entries/all — formerly served by
  # Managers/Concrete/Atlas/Sub/AtlasManager.Entries.cs's
  # GetAllEntriesForConstellationAsync on the god IAtlasManager. Now
  # served by the narrow
  # IAtlasEntryManager.GetAllEntriesForConstellationAsync. AllowAnonymous.
  # An empty list is a valid 200; a 404 would mean the URL moved.
  # ===========================================

  @p1 @atlas @entries
  Scenario: Atlas constellation graph endpoint still responds after the god-manager split
    When I GET "/api/atlas/entries/all"
    Then the response status should be 200

  # ===========================================
  # IAtlasGlossaryManager — glossary terms
  # GET /api/atlas/glossary — formerly served by
  # Managers/Concrete/Atlas/Sub/AtlasManager.Glossary.cs's
  # GetGlossaryAsync on the god IAtlasManager. Now served by the narrow
  # IAtlasGlossaryManager.GetGlossaryAsync. AllowAnonymous.
  # ===========================================

  @p1 @atlas @glossary
  Scenario: Atlas glossary endpoint still responds after the god-manager split
    When I GET "/api/atlas/glossary"
    Then the response status should be 200

  # ===========================================
  # IAtlasHistoryManager — history globe data
  # GET /api/atlas/history — formerly served by
  # Managers/Concrete/Atlas/Sub/AtlasManager.History.cs's
  # GetHistoryAtlasDataAsync on the god IAtlasManager. Now served by the
  # narrow IAtlasHistoryManager.GetHistoryAtlasDataAsync. AllowAnonymous.
  # Empty ports/voyages collections are valid (an unseeded DB is
  # acceptable); a 404 would mean the URL moved.
  # ===========================================

  @p1 @atlas @history
  Scenario: Atlas history globe data endpoint still responds after the god-manager split
    When I GET "/api/atlas/history"
    Then the response status should be 200

  # ===========================================
  # IAtlasHistoryManager — per-user progress snapshot
  # GET /api/atlas/progress — formerly served by
  # Managers/Concrete/Atlas/Sub/AtlasManager.History.cs's
  # GetUserProgressAsync on the god IAtlasManager. Now served by the
  # narrow IAtlasHistoryManager.GetUserProgressAsync via the shared
  # IAtlasProgressionWriter.BuildProgressDtoAsync helper. [Authorize] —
  # a 200/401 here means the auth gate survived the split; a 404 would
  # mean the URL moved.
  # ===========================================

  @p1 @atlas @progress
  Scenario: Atlas per-user progress endpoint still requires auth after the god-manager split
    When I GET "/api/atlas/progress"
    Then the response status should be 401
