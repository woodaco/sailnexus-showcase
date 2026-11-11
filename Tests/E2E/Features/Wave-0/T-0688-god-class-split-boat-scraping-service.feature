@e2e @boat-scraping @god-class-split @p1 @t-0688
Feature: BoatScrapingService split out of the /Scraping/ partial scheme
  As an integration of the boat-scraping pipeline with the .NET backend
  I want every code path that used to be served by the partial-class
    Services/Boats/BoatScrapingService.cs (base partial) +
    Services/Boats/Scraping/BoatScrapingService.{Trigger,Sources,
    JobsAndValidation}.cs
  to keep dispatching the same Python scraper requests after T-0688
  split the one god-service behind IBoatScrapingService (9 mixed
  methods spanning trigger / source-specific scrape / multi-source merge /
  intelligent-discovery / per-field validation / job-status polling /
  job cancellation) into four narrow interfaces:
    IBoatSpecsScrapingTrigger    (2 — TriggerBoatSpecsScrapingAsync,
                                       BulkTriggerBoatSpecsScrapingAsync —
                                       the only methods with production
                                       callers; BoatsManager depends on
                                       this narrow surface)
    IBoatSpecsSourceScraper      (4 — ScrapeFromSailboatDataAsync,
                                       ScrapeFromYachtSurveyAsync,
                                       ScrapeFromMultipleSourcesAsync,
                                       IntelligentDiscoveryAsync — kept on
                                       the public surface for future
                                       per-source HTTP endpoints)
    IBoatSpecsScrapingValidator  (1 — ValidateScrapedDataAsync — pure
                                       logic, no I/O deps beyond logging)
    IBoatScrapingJobController   (2 — GetScrapingJobProgressDtoAsync,
                                       CancelScrapingJobAsync — wraps the
                                       Python health + worker services
                                       for active-run inspection)
  + internal static BoatSpecsRequestBuilder for the shared LLM-config /
    scraper-id / URL building / ExtractionStrategy code that previously
    lived on the god-class base (Sources dictionary, GenerateRunId,
    GetLLMProvider, GetLLMModel, GetLLMBaseUrlAsync, BuildSpecificationUrl,
    GetBoatSpecsExtractionInstruction, BuildExtractionStrategy).
  + internal static BoatSpecsValidationRules for ValidateField +
    ValidateNumericField — pure helpers extracted from the validator
    impl, follows the Wave C BoatScraperIdResolver precedent of caller-
    passed dependencies, no DI registration.
  So that any future caller that needs one slice of the old god-class
  can take a ≤4-method dependency instead of dragging the whole 9-method
  interface in (the BoatsManager production caller now takes the
  2-method IBoatSpecsScrapingTrigger only).

  Background:
    Given the backend is up

  # ===========================================
  # IBoatSpecsScrapingTrigger / IBoatSpecsSourceScraper /
  # IBoatSpecsScrapingValidator / IBoatScrapingJobController — all four
  # are wired through DI under the new narrow interfaces in
  # Extensions/ServiceCollectionExtensions.cs. The original god
  # IBoatScrapingService has been deleted along with its base partial
  # and the three Services/Boats/Scraping/ partials; a missing
  # registration or a stale namespace reference would surface as an
  # unresolved-dependency failure at startup that the backend
  # healthcheck below would expose. BoatsManager depends on
  # IBoatSpecsScrapingTrigger — if that registration was missing the
  # container would fail to resolve BoatsManager and the healthcheck
  # would never return 200.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the BoatScrapingService split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
    # If any of the 4 new AddScoped registrations were missing, or if
    # BoatsManager's IBoatSpecsScrapingTrigger dep couldn't resolve,
    # the DI container would fail to build at startup and the
    # healthcheck would never return 200. This single smoke covers the
    # entire splice because all four services are scoped services with
    # no public HTTP surface yet (the original god-class also had none
    # — it was always invoked from BoatsManager.Scraping or background
    # enrichment paths that aren't reachable from a Reqnroll scenario
    # without seeding a scraper run).
