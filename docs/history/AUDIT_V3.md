# AUDIT_V3 — user-facing /app feature audit (session 7)

Parallel agents + adversarial verification. 15 features. Totals: 0 critical, 2 high, 20 medium, 19 low.
Bugs already FIXED this session (not in this list): analytics char-explosion, top-deals 500, sentinel cards, boat-detail AI 422+lazy-load.


## Dashboard (/app/dashboard) — [working] (2 issues)
- **LOW** [other] userAnalytics is fetched on every dashboard load but never rendered
- **LOW** [other] Activity timeline is fetched and threaded through props but never rendered (replaced by VoyagePreviewCard)

## Boats browse + detail (/app/boats, /app/boats/[id], /boats) — [working] (2 issues)
- **MEDIUM** [phantom-endpoint] Admin "Enrich Data" button calls a nonexistent POST /api/boats/{id}/enrich (404)
  - FE: `frontend/src/lib/services/apiService.ts:2692-2694 (enrichBoat); invoked from frontend/src/routes/app/boats/[id]/+page.svelte:151 (handleEnrich), buttons at lines 597 and 1047`
  - BE: `Controllers/Boats/BoatsController.cs (no {id}/enrich route); Controllers/Boats/BoatEnrichmentController.cs:15 ([Route("api/boatenrichment")], only job-based POST /jobs, /jobs/{id}/approve etc.)`
  - Fix: Either remove the orphaned enrichBoat() method and both admin buttons (detail toolbar line 597 + Data Quality card line 1047), or wire them to the real job-based flow: POST /api/boatenrichment/jobs with the boat id, then poll GET /api/boatenrichment/jobs/{id} for status, surfacing the async job rather than expecting a synchronous enriched Boat. Update the toast copy to reflect a queued job.
- **MEDIUM** [unpopulated-dto] BoatDto mapper drops HullMaterial and broken-out sail-area fields that exist on the entity, so detail-page spec rows never render
  - FE: `frontend/src/routes/app/boats/[id]/+page.svelte:355 (b.hullMaterial — Construction tab), 376-378 (b.sailAreaMain / b.sailAreaJib / b.sailAreaSpinnaker — Performance tab)`
  - BE: `Managers/Concrete/Boats/Models/BoatModelMappingHelpers.cs:23-128 (MapToDtoAsync); fields exist on Models/Listings/Boat.cs:72 (HullMaterial), :100 (SailAreaMain), :103 (SailAreaJib), :115 (SailAreaSpinnaker) and on DTOs/Boats/BoatDto.cs:34-37,41`
  - Fix: Add the missing assignments in BoatModelMappingHelpers.MapToDtoAsync: HullMaterial = boat.HullMaterial, SailAreaTotal = boat.SailAreaTotal, SailAreaMain = boat.SailAreaMain, SailAreaJib = boat.SailAreaJib, SailAreaSpinnaker = boat.SailAreaSpinnaker. Audit the full BoatDto field list against the mapper for any other entity-backed property that is silently defaulted (e.g. KeelOptions, EngineType-equivalents) and map all that have entity columns.

## Boat listings (/app/boat-listings and /app/boat-listings/[id]) — [working] (1 issues)
- **LOW** [ui-ux] Non-premium users see a generic 'No price history available' instead of an upgrade prompt

## Deals (/app/deals — Deal Finder) — [partial] (3 issues)
- **MEDIUM** [unpopulated-dto] DealExplanationPanel reads 5 structured fields the backend DealAnalysisResult never sends (marketComparison, daysOnMarket, strengths, concerns, recommendation)
  - FE: `frontend/src/lib/components/deals/DealExplanationPanel.svelte`
  - BE: `DTOs/Boats/DealAnalysisResult.cs:3-20; Engines/Concrete/DealAnalysisEngine.cs:477-522 (GenerateDealAnalysisSkeletonAsync)`
  - Fix: Either (A) extend the backend: add MarketComparison (avg/median/min/max/sampleSize/percentile computed from the MarketTrend segment the engine already loads), DaysOnMarket (now - FirstSeenDate, already computed for TopDealDto), and parse the LLM output into Strengths/Concerns/Recommendation (or generate them deterministically in GenerateFallbackAnalysis) — populate them in GenerateDealAnalysisSkeletonAsync/PopulateNarrativeAsync; or (B) trim the frontend DealAnalysisResult type and DealExplanati
- **MEDIUM** [contract-drift] 'Recent Price Drops' sort option silently falls back to sort-by-last-updated
  - FE: `frontend/src/routes/app/deals/+page.svelte:128`
  - BE: `Services/Search/SearchFilterService.cs:248-284 (ApplySorting); SortKey constants l21-34`
  - Fix: Add a 'recentpricereduction' sort key to SearchFilterService.ApplySorting that orders listings with a recent (<=30d) PriceHistory drop first (e.g. join/subquery on PriceHistories where OldPrice > Price within the window, then by magnitude), matching the HasRecentPriceReduction logic already in DealAnalysisEngine.HasRecentPriceReduction. Alternatively remove the sort option if the ordering can't be supported.
- **LOW** [contract-drift] Frontend DealAnalysisResult declares priceVsMarketPercent which the backend does not send

## Recommendations (/app/recommendations) — [working] (1 issues)
- **LOW** [contract-drift] Alternatives tab shows raw snake_case category as card title instead of the human Title the backend provides

## Favorites + submissions (/app/favorites, /app/my-submissions, /app/submit-listing, /app/submit-model) — [working] (2 issues)
- **MEDIUM** [contract-drift] Favorites page assumes /api/favorites carries hasAlert/alertId, but the DTO has neither — existing price-drop alerts always render as 'off' on load
  - FE: `frontend/src/routes/app/favorites/+page.svelte:178-199`
  - BE: `DTOs/Boats/FavoriteBoatDto.cs:5-53 (no HasAlert/AlertId); Repositories/Concrete/Dashboard/DashboardRepository.Preferences.cs:106-130 (MapToFavoriteDto never sets them)`
  - Fix: Either (a) populate HasAlert/AlertId in FavoriteBoatDto + MapToFavoriteDto by joining UserFavorites to active BoatWatch AlertSubscriptions keyed on BoatListingId (mirror the dictionary build in BoatListingFavoriteAlertsManager.GetFavoritesWithAlentsAsync lines 43-69), or (b) have the favorites page hydrate alert state from the existing GET /api/listings/favorites endpoint on mount. Option (a) keeps it to one round-trip and matches the page's stated design. Then drop the false comment at lines 17
- **LOW** [contract-drift] createSimilarToFavoritesAlert FE return type declares alertId but page reads response.success only — minor over-typing, no user impact

## Market Intelligence (/app/market-analysis, /app/market-intelligence, /app/market-map) — [partial] (10 issues)
- **HIGH** [contract-drift] Price Predictions request body doesn't bind — 'Load Forecasts' always fails (400) and never populates
  - FE: `frontend/src/routes/app/market-analysis/+page.svelte:126-138`
  - BE: `Controllers/Analytics/MarketController.cs:279 GetPricePredictions; DTO DTOs/Analytics/MarketTrendsDto.cs:76 PricePredictionRequest; Managers/Concrete/MarketTrendAnalysisManager.cs:141-194`
  - Fix: Either send a bindable spec (`make`, plus one of length/year/model) or wire the page to a real listing id. Simplest correct fix: change loadPricePredictions to POST `{ make: selectedManufacturer, timeHorizon: '1year' }` when a manufacturer is selected, and gate the button when manufacturer === 'all' with a hint. Align PricePredictionsData typing with PricePredictionDto (already mostly correct).
- **MEDIUM** [mock-data] Seasonal Patterns panel always shows hardcoded 'Summer'/'Winter' — backend fields never read
  - FE: `frontend/src/routes/app/market-analysis/tabs/TrendsTab.svelte:90,93`
  - BE: `Controllers/Analytics/MarketController.cs:408 GetSeasonalPatterns -> Managers/Concrete/InventoryAnalysisManager.cs:117 GetSeasonalPatternsAsync; DTO DTOs/Analytics/MarketTrendsDto.cs:152 SeasonalPatternsDto`
  - Fix: Map the FE to the real DTO: render `peakDemandPeriod` (e.g. 'June, July, August') for Peak Season and derive a best-value month from `monthlyPatterns` (lowest `priceVsAverage`). Update SeasonalPatternsData in tabs/types.ts to mirror SeasonalPatternsDto (peakDemandPeriod, bestSellingMonths, monthlyPatterns). Remove the hardcoded 'Summer'/'Winter' fallbacks.
- **MEDIUM** [mock-data] Demand Analysis panel always shows hardcoded 'MODERATE'/'STABLE' — backend fields never read
  - FE: `frontend/src/routes/app/market-analysis/tabs/SegmentsTab.svelte:64,70`
  - BE: `Controllers/Analytics/MarketController.cs:327 GetDemandAnalysis -> Managers/Concrete/MarketDemandManager.cs:29; DTO DTOs/Analytics/MarketTrendsDto.cs:102 DemandAnalysisDto`
  - Fix: Render `marketTrend` for the Trend cell and bucket `demandScore` (e.g. >=7 High, >=4 Moderate, else Low) for Demand Level — or show DemandScore/ActiveListings/RecentSales directly. Update DemandAnalysisData in tabs/types.ts to mirror DemandAnalysisDto. Drop the hardcoded fallbacks.
- **MEDIUM** [contract-drift] Opportunities request body doesn't bind — analysis always runs unfiltered (ignores investment range)
  - FE: `frontend/src/routes/app/market-analysis/+page.svelte:211-224`
  - BE: `Controllers/Analytics/MarketController.cs:433 GetMarketOpportunities; DTO DTOs/Analytics/MarketTrendsDto.cs:197 MarketOpportunityRequest; Managers/Concrete/MarketOpportunitiesManager.cs:29`
  - Fix: Send `{ budget: <midpoint or selected>, category: selectedCategory, location: selectedLocation }` so the manager scopes to the price band and filters. The page already has selectedCategory/selectedLocation in scope.
- **MEDIUM** [contract-drift] Competitive Analysis request body doesn't bind — `makes` filter ignored
  - FE: `frontend/src/routes/app/market-analysis/+page.svelte:165-178`
  - BE: `Controllers/Analytics/MarketController.cs:356 GetCompetitiveAnalysis; DTO DTOs/Analytics/MarketTrendsDto.cs:121 CompetitiveAnalysisRequest; Managers/Concrete/CompetitiveAnalysisManager.cs`
  - Fix: Map the manufacturer filter to a field the DTO binds (e.g. add `Make`/`Makes` to CompetitiveAnalysisRequest and have the manager filter on it, or pass `category`). Update the FE request to send the bindable field.
- **MEDIUM** [contract-drift] Top-level 'Price Trend' stat card always renders '--' — reads marketTrends.overallTrend which the DTO never emits
  - FE: `frontend/src/routes/app/market-analysis/+page.svelte:436-451`
  - BE: `Controllers/Analytics/MarketController.cs:252 GetMarketTrends; DTO DTOs/Analytics/MarketTrendsDto.cs:6 MarketTrendsDto; tabs/types.ts:20 MarketTrendsData`
  - Fix: Read the real `priceChange` field for the value (positive/negative -> up/down icon) instead of the nonexistent `overallTrend`. Either rename in the FE type to `priceChange` or have the backend project an `overallTrend` shape; prefer fixing the FE to consume the DTO as-is.
- **MEDIUM** [contract-drift] Top Manufacturers list is broken — FE treats List<TopMake> as Record<string,number>
  - FE: `frontend/src/routes/app/market-analysis/tabs/InsightsTab.svelte:60-76`
  - BE: `DTOs/Analytics/MarketStatsResponse.cs:18,29 (TopMakes: List<TopMake>{Name,Count,AvgPrice,Change}); tabs/types.ts:16 topMakes?: Record<string,number>`
  - Fix: Type topMakes as `{ name: string; count: number; avgPrice: number }[]` in tabs/types.ts and iterate the array directly (`{#each marketInsights.topMakes as m}` using `m.name`/`m.count`). Compute maxCount from `Math.max(...topMakes.map(m=>m.count))`.
- **LOW** [contract-drift] Inventory 'Turnover Rate' renders NaN% — BE field is a string, FE formats it as a number percentage
- **LOW** [contract-drift] Segment cards on Segments tab show blank name and blank listing count
- **LOW** [ui-ux] 'Geographic Opportunities' card is a permanent dead placeholder on an already-Pro page

## Atlas knowledge base (/app/atlas, /bosun, /entry/[slug], /glossary, /progress) — [working] (0 issues)

## Location Intelligence (/app/location) — [partial] (5 issues)
- **HIGH** [fake-success] Trip Planning Wizard never persists the optimized trip and discards the user's budget/dates/travelers
  - FE: `frontend/src/lib/components/location/TripPlanningWizard.svelte:235-260, 424-428; frontend/src/lib/components/location/trip-wizard/StepReview.svelte (display-only)`
  - BE: `Controllers/Location/LocationIntelligenceController.cs:486-502 (POST optimized-trips) + Managers/Concrete/LocationIntelligenceManager.cs:503+ (SaveOptimizedTripAsync persists to DB); OptimizeTripRequest supports TripDate/Travelers/PreferredMethod/Budget/ReturnToStart`
  - Fix: Pass tripDetails (budget, tripDate, travelers, preferredMethod) and the user's start lat/lng into apiService.optimizeTrip. Add a real Save action on the review step that calls apiService.saveOptimizedTrip / POST optimized-trips and surfaces success/failure. Thread userLocation from the page through the panel into TripPlanningWizard.
- **MEDIUM** [contract-drift] Market-hotspots request drops the user's location — hotspots are never distance/radius-filtered to the user
  - FE: `frontend/src/lib/components/location/LocationIntelligencePanel.svelte:127-133`
  - BE: `Controllers/Location/LocationIntelligenceController.cs:371-395 (GetMarketHotspots expects latitude/longitude); Services/Location/MarketHotspotsService.cs:131-153`
  - Fix: In LocationIntelligencePanel.loadMarketHotspots, set `params.latitude`/`params.longitude` (matching GetMarketHotspotsRequest) instead of `userLat`/`userLon`. Verify the page-level browser geolocation then reaches the controller and DistanceFromUser/EstimatedTravelCost populate.
- **MEDIUM** [contract-drift] Trip wizard's nearby boat search is dead — checks Array.isArray on a PagedResult object
  - FE: `frontend/src/lib/components/location/TripPlanningWizard.svelte:75-83 and 122-130`
  - BE: `Controllers/Boats/BoatListingsController.cs:174-197 (GetNearbyBoats returns ApiResponse<PagedResult<BoatListingDto>>)`
  - Fix: Read `response.data.items` (or route both calls through apiService.getPaged<T> per the project's API conventions) instead of treating response.data as an array. Then the wizard's proximity boat list and home-region inference work.
- **MEDIUM** [contract-drift] Seasonal insights are always computed for the default Mid-Atlantic region — user location is never sent
  - FE: `frontend/src/lib/components/location/LocationIntelligencePanel.svelte:160-174 (loadSeasonalInsights calls getSeasonalInsights({}))`
  - BE: `Services/Location/SeasonalInsightsService.cs:122-145 (DetermineRegion returns 'Mid-Atlantic' when state and latitude are both null)`
  - Fix: Pass userLocation.lat/lon (and/or homeCity/homeState from userPreferences) into getSeasonalInsights so DetermineRegion resolves the user's real region. Remove the 'For now' placeholder comment once wired.
- **LOW** [phantom-endpoint] Dormant apiService methods target location routes that do not exist on the controller

## Alerts + notifications (/app/alerts, /app/notifications) — [working] (4 issues)
- **MEDIUM** [unpopulated-dto] CSV export 'Match History' section is permanently empty — backing store field is never populated
  - FE: `frontend/src/lib/components/alerts/page/csvExport.ts:40`
  - BE: `frontend/src/lib/stores/notificationManagementStore.svelte.ts:171-175 (loadAlertHistory no-op); NotificationEventsController.cs:38 (real feed that should source it)`
  - Fix: Either implement loadAlertHistory() to fetch GET /api/notifications (paged) and map NotificationEventDto -> the history rows, calling it before export; or change exportAlertSubscriptionsCsv to fetch the notification feed directly (apiService.getPaged('/api/notifications', {pageSize: ...})). Then map createdUtc/title/severity/deepLink into the existing history columns. Remove the dead PriceAlertHistoryDto shape if no endpoint returns it.
- **LOW** [fake-success] Notification Status card shows hardcoded 'Configured' badges for Email + Push regardless of actual config
- **LOW** [contract-drift] Per-device 'Test' button ignores the device and triggers an all-subscriptions test push
- **LOW** [other] Stale code comment claims the History tab is a no-op, but it works

## User analytics (/app/analytics) — [working] (2 issues)
- **LOW** [other] Stale code comment falsely claims a lat/lon query-param binding bug in nearMeStore
- **LOW** [other] Seasonal-insights baseline uses a hardcoded regional climate-season table (overlaid with real DB aggregates)

## Billing + checkout (/app/billing, /checkout, /checkout/success, /subscription, /pricing) — [working] (2 issues)
- **LOW** [contract-drift] billing-history endpoint takes page/pageSize but returns a bare List, not the canonical PagedResult envelope
- **LOW** [mock-data] No-Stripe checkout summary falls back to a hardcoded price guess when the plan catalog fails to load

## Profile + settings (/app/profile, /app/settings) — [working] (3 issues)
- **MEDIUM** [unpopulated-dto] "Time on Platform: 0 hours" — UserStatsDto.TimeOnPlatform is never assigned anywhere in the backend
  - FE: `frontend/src/routes/app/profile/+page.svelte:599-601`
  - BE: `Managers/Concrete/UserManager.cs:809-823 (stats block in MapToUserDto); DTOs/Analytics/UserStatsDto.cs:8`
  - Fix: Either compute TimeOnPlatform from real data (e.g. sum of session durations from UserSessions, or aggregate dwell time) and assign it in MapToUserDto, or remove the 'Time on Platform' row from the profile Recent Activity card and drop the unused DTO field. Don't ship a permanently-zero stat.
- **MEDIUM** [fake-success] Profile page 'Connect Google' button only shows a 'Coming Soon' toast even though a real OAuth link flow exists and works in Settings
  - FE: `frontend/src/routes/app/profile/+page.svelte:213-220 (handleConnectGoogle) and 405-451 (Connected Accounts card)`
  - BE: `Controllers/Users/AuthOAuthController.cs:280 (oauth/{provider}/link-challenge), :302 (link-callback), :362 (unlink); frontend/src/lib/components/auth/ConnectedAccountsPanel.svelte:40-66`
  - Fix: Replace the profile page's bespoke Connected Accounts card + handleConnectGoogle stub with the real ConnectedAccountsPanel component (or remove the profile card entirely and rely on the Settings > Security panel). Either way, delete the 'Coming Soon' toast — the OAuth link/unlink backend is live.
- **MEDIUM** [missing-feature] Notifications + privacy toggles persist to a JSON blob that no subsystem reads — saving them has no behavioral effect
  - FE: `frontend/src/routes/app/settings/sections/NotificationsSection.svelte:63-101 and PrivacySection toggles via +page.svelte:286-291`
  - BE: `Controllers/Users/SettingsPreferencesController.cs:76 (prefs.SettingsJson = SafeJson.Serialize(request)); Models/Common/UserPreferences.cs (SettingsJson column)`
  - Fix: For each persisted toggle, either wire a consumer (e.g. gate the weekly-digest/market-update email jobs and analytics emission on the stored preference) or remove the toggle from the UI so the page doesn't imply control it doesn't have. Prefer wiring the notification-type toggles into the digest/market-update senders since the persistence layer already exists.

## Globe Explorer (/app/globe) — [working] (1 issues)
- **LOW** [contract-drift] MarketHotspotsOverlay sends userLat/userLon/maxDistance query params that the backend endpoint never reads

## Specifications Browser (/app/specifications) — [partial] (3 issues)
- **MEDIUM** [contract-drift] Four sortable column headers are silently no-ops (FE sort keys don't match backend switch)
  - FE: `frontend/src/routes/app/specifications/+page.svelte:438,448,461,471`
  - BE: `Services/Search/BoatSearchFilterService.cs:106-129 (ApplySorting)`
  - Fix: Align the keys: change FE handleSort args to the backend vocabulary ('year','length') OR extend ApplySorting to accept 'yearintroduced' and 'lengthoverall' aliases. For averageListingPrice/listingCount, push the listing aggregate into the IQueryable (GroupBy/subquery on BoatListings where IsActive) before pagination so it can be ordered server-side, then add 'averagelistingprice'/'listingcount' cases to the switch. Add a test asserting each column header produces a distinct ordering.
- **MEDIUM** [unpopulated-dto] Modal fields HullMaterial / PHRFRating / EngineMakeModel / HoldingTankCapacity exist on entity+DTO but are never mapped
  - FE: `frontend/src/routes/app/specifications/sections/BoatDetailModal.svelte:118-121,176-180,224-227,248-252`
  - BE: `Managers/Concrete/Boats/Models/BoatModelMappingHelpers.cs:18-128 (MapToDtoAsync)`
  - Fix: Add HullMaterial, PHRFRating, EngineMakeModel, HoldingTankCapacity (and, for completeness, the other entity-backed DTO fields the mapper omits: HullConfiguration, KeelOptions, SailAreaMain/Jib/Spinnaker/Total, InteriorLayout, EngineType/Standard/HorsepowerStandard/FuelType/Options, HoldingTankCapacity, MaxSpeed, CruisingSpeed, MotorRange, BoatType, IntendedUse, CECategory, BuildQuality, source URLs, Notes) to the MapToDtoAsync initializer. The mapper's own docstring claims byte-for-byte DTO fide
- **LOW** [unpopulated-dto] HullType / RigType never mapped → Hull and Rig filter dropdowns are empty and table/modal badges never render