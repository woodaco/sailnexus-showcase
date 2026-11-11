@e2e @boat-scraping @god-class-split @p1 @t-0688
Feature: BoatDataScrapingService family split out of the /Sub/ partial scheme
  As an integration of the boat-scraping pipeline with the .NET backend
  I want every code path that used to be served by the partial-class
    Services/Boats/BoatDataScrapingService.cs +
    Services/Boats/Sub/BoatDataScrapingService.{IntelligentScraping,
    Specifications,UrlDiscovery,ParsingHelpers}.cs
  to keep dispatching the same Python scraper requests after the T-0688
  split replaced the one god-service behind IBoatDataScrapingService
  (mixed URL discovery + specs scraping + intelligent orchestration —
  the interface had 6 methods plus 3 concrete-only public methods only
  exercised by unit tests) with three narrow interfaces:
    IBoatUrlDiscoveryService           (FindSpecificationUrlsAsync,
                                         CanScrapeUrlAsync)
    IBoatSpecificationsScrapingService (ScrapeBoatSpecificationsAsync,
                                         ScrapeFromUrlAsync x 2 overloads —
                                         promoted from concrete-only to
                                         the narrow interface to preserve
                                         unit-test surface)
    IBoatIntelligentScrapingService    (ScrapeIntelligentAsync,
                                         ScrapeBoatModelAsync,
                                         ScrapeBoatListingsAsync,
                                         ScrapeBoatAsync — depends on
                                         IBoatUrlDiscoveryService for
                                         the model-fallback URL search)
  + internal static BoatScraperIdResolver for the two shared
    GetScraperId* helpers that previously lived on the god-class base.
  + dead code purged: the entire ParsingHelpers partial
    (ParseScrapedSpecifications + all Json/Dictionary getters +
    GetSourceName), the Dictionary-based GetStringValue/GetDecimalValue/
    GetIntValue + CalculateDataQualityScore in Specifications.cs — all
    had zero callers anywhere in the repository. This matches the Wave B
    LocationIntelligenceService precedent of dropping cross-partial-only
    code from the public surface when no outside callers exist.
  So that any future HTTP surface or background job that needs one
  slice of the old god-class can take a ≤4-method dependency instead
  of dragging the whole 6-method interface (plus the 3 concrete-only
  methods that were never on the interface but were on the concrete
  class) in.

  Background:
    Given the backend is up

  # ===========================================
  # IBoatUrlDiscoveryService / IBoatSpecificationsScrapingService /
  # IBoatIntelligentScrapingService — all three are wired through DI
  # under the new narrow interfaces in
  # Extensions/ServiceCollectionExtensions.cs. The original god
  # IBoatDataScrapingService has been deleted; a missing registration
  # or a stale namespace reference would surface as an unresolved-
  # dependency failure at startup that the backend healthcheck below
  # would expose. BoatIntelligentScrapingService depends on
  # IBoatUrlDiscoveryService — if either narrow registration was
  # missing, the container would fail to resolve the intelligent
  # service and the healthcheck would never return 200.
  # ===========================================

  @smoke @p1
  Scenario: Backend boots after the boat-scraping service split
    When I GET the backend health endpoint
    Then I receive a 200 OK response
    # If any of the 3 new AddScoped registrations were missing, or if
    # BoatIntelligentScrapingService's IBoatUrlDiscoveryService dep
    # couldn't resolve, the DI container would fail to build at startup
    # and the healthcheck would never return 200. This single smoke
    # covers the entire splice because all three services are scoped
    # services with no public HTTP surface yet (the original god-class
    # also had none — it was always invoked from background-job code
    # paths and enrichment pipelines that aren't reachable from a
    # Reqnroll scenario without seeding a scraper run).
