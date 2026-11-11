# AUDIT V2 — fresh verification (2026-06-14) — verdicts: {'broken': 1, 'partial': 18, 'working': 9} | 120 issues across 28 features

## CRITICAL + HIGH (39)

### [CRITICAL] semantic-clustering: Clustering payload drift: .NET nests boat fields in PascalCase Metadata; Python reads lowercase top-level keys -> every row dropped -> 0 clusters
- Evidence: Jobs/SemanticAnalysisTriggerJob.cs:349-371 builds ContentItemData with top-level keys Id/Title/Content/Url and puts price/length/make/etc. ONLY inside Metadata (e.g. Metadata["price"], Metadata["length"]). Managers/Concrete/Semantic/Internal/SemanticPayloadHel
- Fix: Flatten boat fields to lowercase top-level keys on the .NET side before sending. In Jobs/SemanticAnalysisTriggerJob.cs (both AnalyzeAllListingsAsync and TriggerPostScraperAnalysisAsync) build content items as flat snake_case dicts exactly like TriggerMarketMapReclusterAsync already does (same file lines 676-695: id/title/make/model/year/p

### [CRITICAL] boats-browse: Boat-models text search is wire-broken: FE sends `query=`, server reads `Search`
- Evidence: frontend/src/routes/app/boats/+page.svelte:269 and routes/boats/+page.svelte:104 call searchBoatModels({ query: searchQuery, ... }). apiService.searchBoats (apiService.ts:2479-2495) serializes every key literally -> GET /api/boats?query=catalina. Server DTO DT
- Fix: In frontend/src/lib/services/apiService.ts searchBoats(), map the incoming `query`/`searchTerm` to `search` before serializing (or rename the field the page passes). Concretely: build params with `if (searchRequest.query) params.append('search', searchRequest.query)` and strip `query`/`searchTerm`. Alternatively add `[FromQuery(Name="quer

### [CRITICAL] boats-browse: Boat-models spec filters (make/length/year/category/hull/rig) are client-side only and lost on pagination
- Evidence: app/boats/+page.svelte:202-205 loadBoats() sends ONLY { page, pageSize } to searchBoatModels — never make/length/year/etc. applyFilters() (lines 286-324) filters `boats` (the 24 loaded rows) in JS via filterStore.state. goToPage()->loadBoats() (418-422) refetc
- Fix: Make loadBoats() build a real BoatSearchRequest from filterStore: map filterStore.state.make->makes, lengthRange->MinLength/MaxLength, yearRange->MinYear/MaxYear, category->categories, hullType->hullTypes, rigType->rigTypes, designer->designers, builder->builders, blueWater->blueWaterCapable, search box->search, plus page/pageSize/sortBy.

### [CRITICAL] admin-enrichment: Enum serialization drift: backend sends string enums, frontend treats them as numbers — moderation queue is dead
- Evidence: Program.cs:137 (MVC) and Program.cs:549 (SignalR) both add JsonStringEnumConverter, so DTOs/Enrichment/BoatEnrichmentJobDto.cs (Scope/Status/Priority/CurrentStage/Moderation as raw enums) and EnrichmentJobStatusEvent serialize as strings (e.g. "AwaitingModerat
- Fix: Pick one canonical wire form for the HTTP/SignalR enrichment surface. Simplest: change the frontend to string enums — in frontend/src/lib/types/enrichment.ts make EnrichmentStatus/Scope/Stage/Priority/ModerationStatus string enums (e.g. AwaitingModeration = 'AwaitingModeration') so label-map keys and === comparisons match the wire, and ch

### [HIGH] semantic-clustering: Default System.Text.Json serialization in orchestrator emits PascalCase keys to the snake_case Python contract
- Evidence: Managers/Concrete/Semantic/SemanticAnalysisOrchestrator.cs:55 `var jsonContent = new StringContent(JsonSerializer.Serialize(payload), ...)` uses no JsonSerializerOptions, so the ContentItemData objects serialize as Id/Title/Content/Url/Metadata. Python BaseScr
- Fix: Either (preferred) emit flat snake_case content items as in issue #1, or pass a JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower } to JsonSerializer.Serialize at SemanticAnalysisOrchestrator.cs:55 (and ideally centralize it on IPythonScraperHttpClient so all Python payloads share one casing policy). Casing al

### [HIGH] recommendations: Phantom endpoint: page interaction tracking POSTs to /api/user-interactions (404 — route exists nowhere)
- Evidence: frontend/src/lib/services/recommendationService.ts:41 `await fetch('/api/user-interactions', { method: 'POST', ... })` with payload {boatListingId, interactionType, properties}. No backend route matches: grep for 'user-interactions' across all Controllers/*.cs
- Fix: In frontend/src/lib/services/recommendationService.ts change the URL to '/api/recommendations/interaction' and remap the payload to the backend contract: { boatId: payload.boatListingId, interactionType: payload.interactionType, details: ... }. Also route it through apiService.post (it already adds auth+CSRF and unwraps the ApiResponse en

### [HIGH] recommendations: Alternatives tab broken by DTO drift: boatIds/avgPrice/count don't exist on backend AlternativeOption
- Evidence: FE type AlternativeOption (recommendations.ts:88-94) declares boatIds:number[], avgPrice, count. AlternativesTab.svelte renders formatPrice(alternative.avgPrice) (line 50), alternative.count (line 57), and `goto(.../boat-listings?boats=${alternative.boatIds.jo
- Fix: Pick one contract and align both sides. Recommended: extend AlternativeOption.cs with BoatIds(List<int>), AvgPrice(decimal), Count(int) and populate them in FindAlternativeOptionsAsync (the higher-budget/older-models queries already select bl.Id/bl.Price so they can compute these; the location branch needs a boat-id projection). Then drop

### [HIGH] market: Opportunities tab reads non-existent DTO fields — Investment Opportunities + Competitive Landscape always render empty
- Evidence: frontend/.../tabs/OpportunitiesTab.svelte:26 reads competitiveAnalysis.topCompetitors[].{make,avgPrice,marketShare} and :63 reads marketOpportunities.topOpportunities[].{category,roiEstimate,riskLevel}. Backend CompetitiveAnalysisDto (DTOs/Semantic/Competitive
- Fix: Align the FE OpportunitiesTab + tabs/types.ts to the real DTOs: map competitiveAnalysis.competitors / marketShare, and treat MarketOpportunityDto as a single object (OpportunityType, PotentialValue, RiskScore, Recommendations). Alternatively change the BE managers/DTOs to return the array shapes the UI expects. Either way pick one canonic

### [HIGH] market: Export Report is broken: binary File() response unwrapped as JSON → empty download
- Evidence: apiService.exportMarketReport (apiService.ts:2826) calls post<Blob>('/api/market/export'), which routes through request() (post:2361). request() at apiService.ts:2196-2221 returns {success:true, data:undefined} whenever content-type is not application/json. Ma
- Fix: Add a dedicated blob path: give apiService a downloadBlob(endpoint, body) that does fetch + response.blob() (the pattern already exists at apiService.ts:2741), and call it from exportMarketReport. Update +page.svelte exportMarketReport to consume the blob directly instead of response.data.

### [HIGH] market: Price-predictions request body mismatch → BE throws ArgumentException (400), Trends-tab forecast never loads
- Evidence: +page.svelte loadPricePredictions (market-analysis/+page.svelte:127-132) posts {boatMakes:[...], forecastMonths:12, includeConfidenceIntervals:true}. PricePredictionRequest (DTOs/Analytics/MarketTrendsDto.cs:83-99) only has BoatListingId, Make, Model, Year, Le
- Fix: In loadPricePredictions, send the fields the DTO actually reads (e.g. {make: selectedManufacturer, model/length/year as available, timeHorizon}). For an aggregate market forecast (no specific boat), add a real aggregate-forecast endpoint/branch instead of reusing the per-listing PricePredictionRequest.

### [HIGH] deals: Deal-score filter dropdown is broken: PagedResult vs array contract drift
- Evidence: DealScoreController.cs:19-25 returns ApiResponse<PagedResult<DealScoreThreshold>> (body data = {items,totalCount,...}). FE apiService.ts:2597-2599 types/consumes it as DealScoreThreshold[] via get<DealScoreThreshold[]>, and request<T> (apiService.ts:2249-2258)
- Fix: In apiService.ts getDealScoreThresholds, fetch as PagedResult and return its items: change to `const p = this.get<PagedResult<DealScoreThreshold>>('/api/deal-score-thresholds')` and map result.data?.items ?? [] (return ApiResponse<DealScoreThreshold[]> built from items). Then update deals.test.ts:165-171/200-205 mocks to the real `{ items

### [HIGH] deals: Deal-analysis tier gate is inconsistent: single endpoint is ungated, batch is gated
- Evidence: BoatListingDealsController.cs:67-68 GetDealAnalysis has only [Authorize] — no CanUseAIFeaturesAsync check. The batch endpoint (same file lines 94-127) calls _subscriptionEnforcement.CanUseAIFeaturesAsync and returns DeniedTier for non-Pro users; the deals page
- Fix: Add the same tier check to GetDealAnalysis in BoatListingDealsController.cs: resolve userId from the NameIdentifier claim and call _subscriptionEnforcement.CanUseAIFeaturesAsync(userId); return 403 (or DeniedTier) when false. Match the batch endpoint's enforcement so the single and batch paths gate identically.

### [HIGH] boat-detail: Admin 'Enrich Data' button hits a phantom route (404) on BOTH detail pages
- Evidence: apiService.enrichBoat() posts to `/api/boats/${boatId}/enrich` (frontend/src/lib/services/apiService.ts:2661-2663). No such route exists: BoatsController ([Route("api/boats")]) has no /enrich action (grep over Controllers/ for Http(Post|Get) ending in 'enrich'
- Fix: Either point enrichBoat() at the real surface — POST /api/boatenrichment/jobs with a StartEnrichmentRunRequest body (and poll/await via SignalR), updating both call sites to handle a job-ticket response rather than an inline enriched Boat — or add a thin `[HttpPost("{id:int}/enrich")] [Authorize(Roles=AdminOrSuperAdmin)]` action on BoatsC

### [HIGH] boat-detail: Single-listing deal-analysis endpoint has no subscription gate — free users bypass the FE premium limit via direct call
- Evidence: GET /api/listings/{id}/deal-analysis is decorated only `[Authorize]` (Controllers/Boats/BoatListingDealsController.cs:67-68); the manager overload GetDealAnalysisAsync(int id) runs the full engine with NO tier check (Managers/Concrete/Boats/BoatListingDealAnal
- Fix: Add `[RequireSubscriptionFeature(SubscriptionFeatures.AI)]` (or the deal-analysis feature flag used elsewhere) to GetDealAnalysis in BoatListingDealsController.cs, OR enforce tier inside GetDealAnalysisAsync(int id) the same way the batch overload does (return a DeniedTier result). Mirror the gating the batch endpoint already implements s

### [HIGH] comparison: AIAnalysisCard advertises AI analysis that does not exist — hardcoded boilerplate masquerades as model output
- Evidence: frontend/src/routes/app/comparison/sections/AIAnalysisCard.svelte:33 titles it 'AI Comparison Analysis', :49 shows 'Analyzing boats with AI...', :99 'Analysis generated on {date}', :102 'Regenerate'. But the text shown (:55 comparisonResult.comparisonAnalysis)
- Fix: Either (a) wire a real AI summary: add an AI-analysis path (reuse the LLM runtime used by BoatsController model-compare) so /api/listings/compare returns comparisonAnalysis + recommendedChoice, and surface them; or (b) stop lying: rename the card to 'Comparison summary', remove the 'Analyzing with AI' spinner copy and 'generated/Regenerat

### [HIGH] comparison: /api/listings/compare round-trip is almost entirely unused — table/radar/grid read local store, backend Metrics never consumed
- Evidence: +page.svelte:550 passes {comparisonBoats} (store) to ComparisonTable, :544 to SpecRadarChart, :516 to BoatCardGrid — none receive comparisonResult.boats. ComparisonTable.svelte:57 iterates category.metrics from local ./metrics.ts (computed from comparisonBoats
- Fix: Decide the source of truth. Preferred: drive ComparisonTable/SpecRadarChart from comparisonResult.boats (the server-mapped DTOs, which carry deal scores/price-per-foot the store may lack) and render the backend Metrics (Best/Worst/Average highlight) in the table instead of recomputing client-side in metrics.ts. If the local store is inten

### [HIGH] favorites: Per-favorite price-alert bell is permanently stuck 'off' — backend never sends hasAlert/alertId on /api/favorites
- Evidence: frontend/src/routes/app/favorites/+page.svelte:191-199 seeds the alert map only from b.hasAlert && b.alertId. The FE type frontend/src/lib/types/boat.ts:399,401 declares hasAlert?/alertId? as OPTIONAL, but the backend FavoriteBoatDto (DTOs/Boats/FavoriteBoatDt
- Fix: Add HasAlert (bool) and AlertId (int?) to DTOs/Boats/FavoriteBoatDto.cs and populate them in DashboardRepository.Favorites.cs / Preferences.cs MapToFavoriteDto by joining UserFavorites against active BoatWatch AlertSubscriptions (mirror the existing GetFavoritesWithAlentsAsync join in BoatListingFavoriteAlertsManager.cs:43-69). Alternativ

### [HIGH] boats-browse: Boat-models sort is client-side over current page only; server SortBy ignored
- Evidence: app/boats/+page.svelte applySorting() (370-416) sorts the in-memory array; searchBoatModels is never called with sortBy. Server BoatSearchRequest.SortBy + BoatSearchFilterService.ApplySorting (line 106-127) exist and are real but unused from this page. Sorting
- Fix: Route handleSortChange through loadBoats() with searchRequest.sortBy set (same fix as the filter issue above); remove the local applySorting reorder.

### [HIGH] dashboard: Recommendations widget never renders any data — FE consumes a bare array but backend returns PagedResult
- Evidence: Backend DashboardController.cs:94-104 returns ApiResponse<PagedResult<RecommendationDto>> (recommendations.ToPagedResult(page,pageSize) → body data = {items, totalCount, page, pageSize, totalPages}). FE apiService.ts:2886-2888 types getRecommendations as ApiRe
- Fix: In frontend/src/lib/stores/dashboardStore.svelte.ts unwrap the paged shape like the other list endpoints: state.recommendations = (recommendations.value.data?.items ?? []) as RecommendationDto[]; and change apiService.ts:2886-2887 getRecommendations return type to ApiResponse<PagedResult<DashboardRecommendationDto>> with this.get<PagedRes

### [HIGH] app-analytics: Near Me 'Nearby Listings' card is broken by FE/BE DTO drift (boatListingId/distanceMiles/city/state/image all undefined)
- Evidence: Backend Managers/Concrete/LocationIntelligenceManager.cs:205-217 returns NearbyBoatDto with fields Id, Title, Location, Latitude, Longitude, Price, Year, Make, Model, DistanceKm (definition Managers/Abstract/ILocationIntelligenceManager.cs:114-126 — no City/St
- Fix: Align the contract at the source layer. In Managers/Concrete/LocationIntelligenceManager.cs:205, populate a NearbyBoatDto whose shape the UI consumes: add BoatListingId (set = b.Id), DistanceMiles (= DistanceKm / 1.609m), City, State, PrimaryImageUrl (project b.City/b.State/b.MainImageUrl in the Select at lines 186-201), and DealScore; ex

### [HIGH] journey-voyage: Share modal renders OG social-preview image against a non-existent endpoint (/api/voyage/public/{token}/og.png)
- Evidence: JourneyShareModal.svelte:44 builds ogImageUrl = `/api/voyage/public/${result.token}/og.png` and an <img src={ogImageUrl}> is rendered at line 247. No controller is routed at api/voyage (grep for Route("api/voyage") returns nothing; the only journey routes are 
- Fix: Either implement the endpoint or remove the false affordance. Real fix: add an action to JourneyShareController, e.g. [HttpGet("public/{token}/og.png")][AllowAnonymous] returning File(pngBytes, "image/png") rendered from the snapshot payload (SkiaSharp/ImageSharp), and surface it via <meta property="og:image"> on the public page head. If 

### [HIGH] journey-voyage: Dream Boats tab: FE DreamBoatRawItem contract does not match backend FavoriteBoatModelDto (nested vs flat) — cards render blank
- Evidence: journeyStore.loadDreamBoats() (journeyStore.svelte.ts:489-500) GETs /api/favorites/models and passes res.data.items into buildDreamBoatEntries. dreamBoatService.ts:19-29 declares DreamBoatRawItem = { id; boatId; boat:{make,model,year,primaryImageUrl}; createdD
- Fix: Align the FE type to the actual flat camelCased DTO: change DreamBoatRawItem to { id:number; boatId:number; make?:string|null; model?:string|null; yearIntroduced?:number|null; primaryImageUrl?:string|null; dateAdded:string } and update buildDreamBoatEntries (dreamBoatService.ts) to read item.make / item.model / item.yearIntroduced / item.

### [HIGH] profile-settings: Subscription settings tab is broken: PascalCase/camelCase contract drift always renders 'Free Plan'
- Evidence: Backend serializes camelCase (Program.cs:131 PropertyNamingPolicy=CamelCase), so GET /api/subscription/status (Controllers/Users/SubscriptionController.cs:105-120, UserSubscriptionDto.Plan/Status/RenewsOn/Features) emits {plan, status, renewsOn, features}. The
- Fix: In SubscriptionSection.svelte (and the SubscriptionData type in settings/+page.svelte:55-61) rename all property reads to camelCase: data.plan, data.status, data.renewsOn, data.features. Update the type to {plan?: string; status?: string; renewsOn?: string; features?: string[]}. No backend change needed.

### [HIGH] notifications: Bell dropdown mark-read never persists — real /mark-read endpoint is orphaned
- Evidence: frontend/src/lib/components/common/NotificationDropdown.svelte:32-50 handleNotificationClick() and markAllAsRead() call only notificationStore.markNotificationAsRead(id) (local state) with comments 'server-side persistence is handled via SignalR' and 'Server p
- Fix: Add markRead(id) to notificationStore that calls apiService.post(`/api/notifications/${id}/mark-read`) and on success sets the local row's isRead/readAt; have NotificationDropdown.handleNotificationClick await it. For markAllAsRead, either loop the endpoint or add a backend bulk mark-all endpoint. Remove the 'not yet implemented' comments

### [HIGH] notifications: Per-device Test button targets ALL devices, not the selected one
- Evidence: frontend/src/lib/components/notifications/DeviceManager.svelte:120-142 calls apiService.testDeviceNotification(device.id) per device. apiService.ts:3393-3395 testDeviceNotification(_deviceId) ignores the id and POSTs /api/push/test. Backend PushSubscriptionCon
- Fix: Add a backend route POST /api/push/test/device/{subscriptionId:int} (or accept an endpoint in the body) in PushSubscriptionController that calls a WebPushService overload sending to a single subscription owned by the user; update apiService.testDeviceNotification to pass the id to it. Alternatively, if single-device test is out of scope, 

### [HIGH] billing-subscription: Checkout success page fakes 'Successfully upgraded' and never calls the verify-session endpoint built for it (orphaned BE route)
- Evidence: frontend/src/routes/checkout/success/+page.svelte:126-159 renders 'Successfully upgraded to {planName}!' + 'Active' badge + 'A receipt has been sent' unconditionally; onMount (lines 47-78) only calls fetchStatus()/fetchUsage() and never reads session_id beyond
- Fix: In checkout/success/+page.svelte onMount, after reading session_id call apiService.get<CheckoutVerificationDto>(`/api/billing/verify-session/${session_id}`); only render the success state when response.success is true, and drive planName/status from response.data (PlanId/Status). On 402/409/403/404 show an appropriate pending/error state 

### [HIGH] billing-subscription: Reactivate and Downgrade handlers ignore response.success — a backend 400 shows a fake success toast
- Evidence: frontend/src/routes/app/billing/+page.svelte:202 `await apiService.put('/api/subscription/update', { cancelAtPeriodEnd: false })` and :248 `await apiService.put('/api/subscription/update', { newPlanId: planId })` — neither inspects the returned ApiResponse.suc
- Fix: Capture the result and branch on it: `const r = await apiService.put<SubscriptionResultDto>('/api/subscription/update', {...}); if (!r.success || !r.data?.success) { show error toast with r.error; return; }` before fetchStatus() and the success toast — mirroring subscriptionStore.update() which already checks `response.success && response

### [HIGH] billing-subscription: Invoice PDF download is broken: apiService.request never reads response.blob(), so data is always undefined
- Evidence: frontend/src/routes/app/billing/+page.svelte:330-345 calls apiService.get<Blob>('/api/billing/invoices/{id}/pdf') and bails to a 'Download Failed' toast when !response.data. But request() (apiService.ts:2197-2221) only parses application/json; for any non-JSON
- Fix: Add binary support to request(): accept a responseType/accept option; when the response content-type is not application/json (or caller requests blob), `return { success:true, data: await response.blob() as T }` instead of discarding the body. Then have get<Blob> / the export helpers pass that flag. Minimal scoped fix for billing: a dedic

### [HIGH] admin-dashboard: QuickActions export buttons call a non-existent URL prefix (404)
- Evidence: frontend/src/lib/components/admin/QuickActions.svelte:25 window.open('/api/admin/scrapers/data/export/configurations') and :29 '/api/admin/scrapers/data/export/performance/pdf'. The real controller is Controllers/Scrapers/ScraperDataController.cs:19 [Route("ap
- Fix: In QuickActions.svelte change both URLs to /api/scrapers/data/export/configurations and /api/scrapers/data/export/performance/pdf, and stop using window.open — route through apiService (see fix below) so the response is downloaded as an authenticated blob like scraperStore.exportConfigurations()/exportRunsToExcel() already do.

### [HIGH] admin-dashboard: Export buttons use window.open with no bearer token — 401 even after the URL is fixed
- Evidence: QuickActions.svelte:24-30 calls window.open('/api/...','_blank'), a top-level browser navigation that carries no Authorization header. ScraperDataController export actions are [Authorize] + [Authorize(Roles=RoleNames.AdminSuperAdminOrModerator)] (ScraperDataCo
- Fix: Replace window.open with an authenticated blob download: const resp = await apiService.get<Blob>('/api/scrapers/data/export/configurations', { headers: apiService.getAuthHeaders(), responseType:'blob' }) then URL.createObjectURL + anchor click. Add a shared apiService.downloadFile(url) helper (none exists today — grep found no blob/downlo

### [HIGH] admin-scrapers: QuickActions scraper export buttons call a phantom /api/admin/scrapers/... route (404)
- Evidence: frontend/src/lib/components/admin/QuickActions.svelte:25 window.open('/api/admin/scrapers/data/export/configurations') and :29 window.open('/api/admin/scrapers/data/export/performance/pdf'). The real controller is ScraperDataController with [Route("api/scraper
- Fix: In QuickActions.svelte change both URLs to drop the 'admin' segment: '/api/scrapers/data/export/configurations' and '/api/scrapers/data/export/performance/pdf' to match ScraperDataController's [Route("api/scrapers/data")].

### [HIGH] admin-scrapers: Create-from-template 'validate' step calls a non-existent endpoint; failure silently swallowed
- Evidence: frontend/src/lib/stores/scraperTemplateStore.svelte.ts:322 POSTs '/api/scrapers/templates/${id}/validate'. ScraperTemplateController (Controllers/Scrapers/ScraperTemplateController.cs, [Route("api/scrapers/templates")]) has search/GET/GET{id}/POST/PUT/DELETE/{
- Fix: Either add a [HttpPost("{id}/validate")] action to ScraperTemplateController delegating to IScraperTemplateManager validation, or remove the validateTemplate() call + UI affordance from CreateFromTemplateModal/scraperTemplateStore if parameter validation is not a real feature.

### [HIGH] admin-enrichment: DLQ replay records user id 0 — broken moderation audit trail
- Evidence: Controllers/Admin/AdminEnrichmentDlqController.cs:97-101 GetUserId() does int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier)) and returns 0 on failure. AspNetUserId is a Guid string, so TryParse always fails → userId 0 is passed to manager.ReplayDeadL
- Fix: Inject IUserService into AdminEnrichmentDlqController and replace GetUserId() with the same async resolve used in BoatEnrichmentController.GetUserIdAsync (await _userService.GetUserIdAsync(aspNetUserId, ct)); pass the resolved int into ReplayDeadLetteredAsync.

### [HIGH] admin-llm: Model Lab /models endpoint returns PagedResult but FE treats it as an array — New Run ModelPicker throws/renders empty
- Evidence: Backend Controllers/Scrapers/ModelLabController.cs:156-168 ListModels returns ApiResponse<PagedResult<ModelLabModelOptionDto>> (options.ToPagedResult(...)). Frontend frontend/src/lib/services/modelLabService.ts:112-118 listModelOptions does apiService.get<Mode
- Fix: In frontend/src/lib/services/modelLabService.ts:112-118 change listModelOptions to use apiService.getPaged<ModelLabModelOption>(`${API}/models?capability=${capability}`) and return result.items ?? []. (Same canonical-envelope rule the rest of the codebase follows for paged endpoints.)

### [HIGH] admin-llm: Model Lab /leaderboard returns PagedResult but FE types it as array — Leaderboard page renders empty
- Evidence: Backend ModelLabController.cs:101-112 GetLeaderboard returns ApiResponse<PagedResult<ModelLabLeaderboardRowDto>> (rows.ToPagedResult(page,pageSize)). Frontend modelLabService.ts:72-82 getLeaderboard calls apiService.get<ModelLabLeaderboardRow[]>(endpoint) and 
- Fix: In frontend/src/lib/services/modelLabService.ts:72-82 use apiService.getPaged<ModelLabLeaderboardRow>(endpoint) and return result.items ?? []. (Drop the manual qs() string-building for page/pageSize; pass filters through getPaged params.)

### [HIGH] admin-scheduling: Analytics tab: 6 DTO fields never populated by engine → 0% KPIs and empty distribution charts
- Evidence: Engines/Concrete/Schedule/ScheduleEngine.Analytics.cs:18-45 (GenerateScheduleAnalyticsAsync) only sets OverallSuccessRate, AverageExecutionTimeMinutes, ScheduleUtilizationRate, LoadBalancingScore, ConflictResolutionRate, OverallHealthStatus. It never sets Succ
- Fix: In Engines/Concrete/Schedule/ScheduleEngine.Analytics.cs GenerateScheduleAnalyticsAsync, populate analytics.SuccessRate (CompletedJobs/TotalJobs), analytics.ConflictCount = conflictsList.Count, analytics.ResolvedConflictCount, analytics.ResourceUtilization (from CalculateScraperResourceUtilizationAsync), and serialize CalculateHourlyDistr

### [HIGH] admin-scheduling: Analytics Success Rate KPI double-scaled → renders ~10000%
- Evidence: Engine returns OverallSuccessRate as a percentage 0-100 (ScheduleEngine.Performance.cs:101 `(double)totalSuccessful / totalExecutions * 100.0`). FE SchedulingAnalytics.svelte:33 computes `successRate: safeNumber(analytics.overallSuccessRate, 0) * 100` and rend
- Fix: Pick one scale. Simplest FE fix: in SchedulingAnalytics.svelte:33 and :35 drop the `* 100` (engine values are already percentages). Verify EfficiencyPanel/other consumers of conflictResolutionRate use the same convention.

### [HIGH] admin-config: Moderator can bypass FE gate to edit OAuth secrets + feature flags (BE more permissive than FE)
- Evidence: Controllers/Admin/OAuthConfigurationController.cs:20 and Controllers/Admin/FeatureFlagsController.cs:13 both use [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)] (Constants/RoleNames.cs:21 = Admin,SuperAdmin,Moderator). But the admin SPA gate at front
- Fix: Tighten both backend controllers to [Authorize(Roles = RoleNames.AdminOrSuperAdmin)] in Controllers/Admin/OAuthConfigurationController.cs:20 and Controllers/Admin/FeatureFlagsController.cs:13 so the BE matches the FE admin-only gate. Editing OAuth credentials and feature flags is admin-grade, not moderation-grade.

### [HIGH] admin-system-health: Audit CSV export 401s — window.open() sends no Bearer token and the backend never reads the auth_token cookie
- Evidence: frontend/src/lib/components/admin/audit/AuditExportDialog.svelte:115 does `window.open(`/api/admin/audit/export/csv?...`)`. That top-level GET carries only cookies, no Authorization header. The endpoint Controllers/Admin/AdminAuditController.cs:69-86 is under 
- Fix: Either (a) in AuditExportDialog.handleExport(), fetch the CSV via apiService (which attaches the Bearer header) into a Blob and trigger a download via an object URL instead of window.open; or (b) add an OnMessageReceived branch in Program.cs that, for the export path, reads `context.Request.Cookies["auth_token"]` into context.Token. Optio


## MEDIUM (30)

- semantic-clustering: Write/trigger clustering endpoints lack admin/AI gating; a direct API call bypasses the admin-only UI
- recommendations: SignalR RequestRecommendationsRefresh silently drops make/type/location/state filters (key-name drift)
- market: Competitive-analysis & opportunities POST bodies ignore user filters (silent default-only results)
- market: Demand Analysis card shows hardcoded fake values (demandLevel/trend don't exist on DTO)
- market: Seasonal Patterns card renders fixed 'Summer'/'Winter' placeholders (peakSeason/bestValueSeason don't exist)
- market: FE-only Pro gate on market-analysis: 5 endpoints are [Authorize]-only, bypassable by a direct API call
- deals: Deals filter 'Make' and 'Location' controls are inert — query keys don't bind on the backend
- deals: dealsStore analytics-deals path is fully implemented but rendered nowhere (dead code)
- boat-detail: AIInsightsSummary upgrade-teaser is dead code on the boat-detail page — non-premium users never see the component
- comparison: Compare error path fabricates a success-looking result from local store data (failure masking)
- comparison: Semantic similarity silently returns 0% when the second boat is outside the top-50 nearest of the first
- favorites: Orphaned endpoint: GET /api/listings/favorites (GetFavoritesWithAlerts) has no frontend caller
- favorites: Batch-delete reports success even when individual removals fail (optimistic masking)
- boats-browse: Orphaned dead page: /boats/+page.svelte (312 lines) never renders
- dashboard: Alert active-toggle optimistic update patches a field the UI never reads (isActive vs pausedUntil)
- dashboard: /api/dashboard aggregate is fetched on every load but its result is never read (wasted expensive round-trip)
- app-analytics: Flagship /api/analytics/deals endpoint + dealsStore.loadAnalyticsDeals are fully orphaned (dead on both ends)
- journey-voyage: Date-range preset (7d/30d) leaves stage/insights/threads/milestones showing stale all-time data
- alerts: Bulk pause optimistically flips isActive, but PauseAsync never sets IsActive=false — pause state silently lost on reload
- profile-settings: Profile page 'Connected Accounts' card is a fake 'Coming Soon' duplicate of the real Security panel
- notifications: Email-frequency dropdown offers Hourly/Never that silently corrupt or no-op the save
- billing-subscription: FE/BE DTO drift: UsageProgressBar 'Scrapers' and 'API Calls' rows read fields the backend never sends, always rendering 0/0 = 'Limit reached'
- billing-subscription: Update Payment Method dialog is non-functional — handler hard-codes an error instead of using the working PUT /payment-method endpoint
- admin-scrapers: Bulk Import/Export tabs are client-side-only; real backend import/export endpoints are orphaned
- admin-scrapers: scraperStore.getTemplates() points at phantom /api/scrapers/data/templates and is fully dead
- admin-enrichment: Live status updates not delivered to admins for jobs requested by other users
- admin-llm: Model Lab /sources/fixtures returns PagedResult but FE types it as array — fixture picker silently empty
- admin-llm: Model Lab service unit tests bake in the WRONG (array) contract, masking the PagedResult drift
- admin-scheduling: Phantom apiService methods pointing at nonexistent routes (dead code)
- admin-scheduling: apiService methods with wrong URLs vs existing routes (dead, would 404 if ever wired)

## LOW (51)

- semantic-clustering: Orphaned apiService.getRecentAnalyses / store.loadRecentAnalyses — never called by any page
- recommendations: trackUserInteraction bypasses apiService (raw fetch) — violates frontend convention
- recommendations: Test suite mocks the phantom /user-interactions URL, masking the dead endpoint
- market: Inventory turnoverRate is a string fed to a numeric percent formatter → NaN%
- deals: 'Recent Price Drops' sort option silently falls back to 'recently updated'
- atlas-learn: Glossary-hover optimistic update masks 401 for anonymous users
- atlas-learn: Bosun chat drops citation summaries it receives (partial use of contract)
- atlas-learn: Bosun RAG depends on a managed LLM + Qdrant that may be absent; degrades to keyword fallback (by design, but answer quality silently drops)
- boat-detail: Model-page handleEnrich expects an inline enriched Boat that the enrichment pipeline never returns synchronously
- comparison: Dead max-boats branch in comparison manager (5-cap unreachable behind a 3-cap)
- comparison: CompareBoats controller accepts a single boat id that the manager then rejects (inconsistent validation)
- favorites: createFavoriteAlert FE assumes response.data.alertId is always a number, but AlertId is nullable
- boats-browse: ComparisonMatrix on /app/boats fabricates listing fields to satisfy BoatListing type
- dashboard: /api/dashboard/analytics fetched every load, result (userAnalytics) rendered nowhere
- app-analytics: /api/analytics/summary and /api/analytics/statistics endpoints are unused by the analytics feature
- app-analytics: marketStore double-unwrap (.data?.data) for price-predictions / seasonal-patterns is dead defensive code masking the real single-envelope shape
- journey-voyage: FE handles live StageAdvanced events that the backend never broadcasts (dead handler branch)
- alerts: MarketWatchSection renders 'Paused' badge off alert.isActive, which PauseAsync never sets — badge is permanently dead
- alerts: Stale/misleading comment claims History tab is a no-op, but AlertHistoryPanel renders real /api/notifications data
- alerts: Dead store getter getActiveAlerts() filters by isActive — unused on alerts page and semantically wrong given pause model
- profile-settings: Orphaned apiService methods call phantom /api/auth/avatar and /api/auth/preferences routes (no controller)
- profile-settings: Profile 'Time on Platform' stat is a hardcoded 0 placeholder
- notifications: Overview 'Email Service / Push Service: Configured' badges are hardcoded, not real status
- notifications: DeviceManager and the page stats load the device list twice via different stores
- billing-subscription: Billing page restores stale localStorage subscription over fresh server data via $effect guards (dev/test only, but masks real fetch results in dev)
- submissions: Marina name lost when editing a listing (DTO has no MarinaName)
- submissions: matchedBoat.yearIntroduced is always undefined on listing edit
- submissions: Pending-listings tab badge drifts after optimistic delete
- submissions: Boat-model edit thumbnails can be blank (reads only img.url, ignores contentUrl)
- submissions: Summary DTO has no Pending/Rejected boat-model counts (feature gap, not a bug)
- auth-mfa: Orphaned authService methods call non-existent routes /api/auth/verify and /api/auth/preferences
- auth-mfa: MFA failed-attempt counter never populates — backend returns remainingAttempts inside the error string, not as a data field
- auth-mfa: Unused authService.refreshAuthToken() sends no request body and would fail the backend's [FromBody] requirement
- help-contact: 429 backend message discarded by apiService
- help-contact: Admin status change reverts silently on failure
- admin-dashboard: RecentListings sends an unrecognized SortBy key — works only by accident of the backend default
- admin-scrapers: CreateFromTemplateModal is an orphaned component (rendered nowhere)
- admin-scrapers: Template store compare/stats methods target phantom routes (latent dead code)
- admin-analytics: Orphaned apiService method getDataQualityMetrics() with mismatched return type
- admin-analytics: Unused per-scraper performance method note (verification only — actually wired)
- admin-clusters-semantic: Two SemanticIntelligenceAdmin GET endpoints lack the admin-role gate (only class-level [Authorize])
- admin-clusters-semantic: GetSemanticIntelligenceConfiguration / diagnostics typed as Dictionary<string,object> — no record DTO, weakening the FE contract
- admin-clusters-semantic: semantic-health page treats analyzeAllListings as synchronous-ish but BE only enqueues a Hangfire job — completion relies entirely on SignalR with no fallback
- admin-enrichment: Redis-stream DLQ (malformed/failed-delivery messages) is never surfaced in the admin DLQ UI
- admin-scheduling: bulkRescheduleJobs DTO drift: FE sends {newTime} but backend binds {Offset:TimeSpan}
- admin-scheduling: Dead apiService methods whose routes DO exist (delete method, keep route)
- admin-config: URL-exclusion list uses 'try-both-shapes' fallback the API contract forbids
- admin-config: Quality-thresholds and resilience/image-processing configs are editable from two places (inline System sections + dedicated pages) with no cross-warning
- admin-system-health: Incident 'Triage' deep-link to ?tab=failed is ignored — system-jobs page never reads the URL param
- admin-system-health: Enrichment health pill is hardcoded 'ok' and never reflects real enrichment state
- admin-system-health: AuditStatistics 'Total Actions' progress bars are decorative fixed widths (75/60/85/90%), not data-driven