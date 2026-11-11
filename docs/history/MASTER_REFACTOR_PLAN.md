# SailboatNexus — Master Refactor Plan

**Generated:** 2026-05-25
**Basis:** 13 parallel independent audits (auth, billing, marketplace, enrichment+AI+images, recs+alerts+notifs, voyage, atlas, market-intel, semantic+adaptive, LLM+managed, scrapers+anti-bot+python, admin+health, cross-cutting code quality)
**Scope policy:** no deferrals, no "future PR" — every surfaced issue lands in a wave below. Per [[feedback_no_scope_cuts_full_impl]] and [[feedback_no_deferred_scope]].

---

## Executive summary

The codebase is **not** uniformly AI vaporware. Substantial subsystems are honestly built — Voyage collectors, Atlas RAG, Managed LLM lifecycle, AlertMatcher/NotificationDispatcher V2 backend, DealQualityMonitor, ScraperStreamConsumer, anti-bot pipeline, MFA, Hangfire orchestration. The codebase falls down at **the seams**: HTTP envelope contract drift, SignalR fan-out from controllers, a critical Pro+ gating gap on AI analysis, a webhook layer with no idempotency, the V2 notification inbox never wired to the SPA, password reset broken end-to-end, refresh tokens in plaintext, CSRF defense as theatre, and a public marketplace UX where filters and comparisons silently lose fidelity.

**Headline P0s (revenue / security / data integrity):**
1. `BoatAIAnalysisController` has **no backend Pro+ gate** — Free users hit the LLM
2. Stripe webhook has **no idempotency**, two parallel routes handle disjoint event subsets, `invoice.payment_failed` is a no-op
3. Admin-granted Pro is **immortal** (synthetic IDs unmatched by webhooks); two Stripe customers per user
4. Password reset **broken end-to-end** (SPA doesn't send `userId`, backend can't function without it)
5. Refresh tokens stored in plaintext with **no reuse detection** (token theft = lifetime hijack)
6. CSRF middleware **skips every Bearer request** — defense is theatre on every authenticated write
7. V2 `AlertEventReceived` SignalR event has **no frontend listener** — bell badge never increments
8. No `GET /api/notifications` endpoint — inbox is **write-only**, users see nothing on login
9. `ScraperHub`/`SemanticIntelligenceHub` expose 20+ client-invokable `Send*` methods — **any authed user can forge broadcasts** to admin monitors
10. `ConfigurationImportExport` writes Redis URLs with embedded credentials to a downloadable JSON
11. Public voyage snapshot **leaks PII** (raw boat titles, marina/city free-text) + no rate limit + ViewCount write-skew race
12. `RunSavedSearch` ignores the `SearchCriteria` JSON — saved searches **silently lose filter fidelity**
13. `PriceModelRetrainJob` writes CSV to `/tmp` — likely **silently no-op in prod** (volume not bind-mounted between containers)
14. `/api/journey/boat/{id}` filters in-memory after SQL `TAKE` — deep-links silently empty
15. `/app` layout has no auth guard — unauth visit = **infinite spinner**
16. UserBoatModelSubmissions `[AllowAnonymous]` on write-adjacent path
17. `appsettings.json` ships connection strings with credential templates (User Id=sa)
18. Refund calculator does `int.Parse(GUID)` → always throws → silently swallowed (refunds quietly fail)
19. Image vision analysis goes over **HTTP** instead of Redis streams (CLAUDE.md architecture violation; no DLQ, no XAUTOCLAIM)
20. `RescheduleJob` is a fake button — logs + returns 200, never reschedules

**Aggregate totals (verified via grep):**
- 129+ envelope violations across controllers (31 `List<T>`, 4 `IReadOnlyList<T>`, 94 `PagedResult<T>`, 113 anonymous `Ok(new {…})`)
- 98 controllers contain zero `ApiResponse` reference
- `apiService.getPaged<T>` called only **2 times** SPA-wide
- 245 defensive `response.success && response.data` ladders
- 16 raw `fetch('/api/...')` sites bypassing apiService
- 53 `.Clients.*` invocations inside controllers (some test-fixture, ~8 production violations)
- 7 controller integration tests for **149 controllers**
- 38 silent-skip branches in `JourneySteps.cs` E2E (test theatre)
- 110 TODO/FIXME/HACK markers; 18 empty catch blocks; 5 `// ignore` swallows
- **0** `NotImplementedException`, **0** commented `DbSet<>`, **0** uses of "unified" (memory rule respected), **0** V2 file suffixes — clean on those fronts

---

## Per-feature verdict table

| Subsystem | Verdict | Headline issue |
|---|---|---|
| Auth + RBAC | Fix (heavy) | Password reset broken, refresh-token plaintext, CSRF theatre, /app no guard |
| Billing + Subs | Rewrite | No webhook idempotency, two Stripe customers, immortal admin-granted Pro |
| Boat catalog | Fix | Comparison no URL state, RunSavedSearch loses filters, envelope drift |
| Enrichment + AI + Images | Fix | No Pro+ gate on AI, missing XAUTOCLAIM, image vision over HTTP |
| Recs + Alerts + Notifs | Fix (broken seam) | V2 SignalR event unwired, no inbox feed endpoint, filters silently dropped |
| Voyage / Journey | Fix | Public snapshot PII leak + no rate limit, in-memory filter after TAKE, E2E theatre |
| Atlas | Polish | Lab routing ignores DB, no quiz coupling, no SEO |
| Market Intel | Fix | 30+ envelope violations, MedianPrice is AveragePrice (UI lie), dead /api/analytics/deals, retrain may be no-op |
| Semantic + Adaptive | Polish | Hub Send* injection vector, RequestSemanticStatus hardcoded |
| LLM + Managed LLM | Polish | No request-log retention, Quantize filename traversal, reconciler steady-state engine bug |
| Scrapers + Anti-bot + Python | Polish | Polly retries missing, callback HTTP duplicates streams, hub Send* injection, 200-on-error health |
| Admin + Health | Fix | Config export leaks creds, RescheduleJob fake, httpbin from prod, Python health 200-on-error |
| Cross-cutting | Mass-fix | 129 envelope violations, getPaged unused, 8 controller hub broadcasts |

---

## Cross-cutting themes (treat as mass-fix work items)

### Theme A — API envelope sweep (CLAUDE.md "API conventions")
Every JSON controller must return `ActionResult<ApiResponse<T>>` / `ActionResult<ApiResponse<PagedResult<T>>>`. **No** bare `List<T>` / `IReadOnlyList<T>` / `PagedResult<T>` / anonymous `Ok(new {…})`. Single-PR sweep ~150 controller edits + ~113 anonymous-Ok conversions to typed DTO records. Affects: every feature.

### Theme B — Frontend canonical client adoption
Adopt `apiService.getPaged<T>` on every paged endpoint. Delete the 245 `response.success && response.data` ladders. Convert the 16 raw `fetch('/api/…')` sites. Delete `frontend/src/lib/stores/analytics/_unwrap.ts` and the favorites `data.Items || data.items` shape-branch ladder.

### Theme C — SignalR fan-out hygiene
All broadcasts originate inside stream consumers / background services / Hangfire jobs. Move broadcasts out of: `SemanticIntelligenceController`, `SemanticIntelligenceMarketController`, `SemanticIntelligenceAnalyticsController`, `SemanticIntelligenceRecommendationsController`, `SemanticIntelligenceAdminController`, `FixturePipelineController`, `ExtractionCaptureController`, `ScraperManagementController`, `AdaptiveLearningConfigurationManager`. Hub `Send*` server methods on `ScraperHub` + `SemanticIntelligenceHub` (20+ each) are client-invokable broadcast endpoints — delete them; clients should subscribe, not push.

### Theme D — Pro+ gating attribute
Create `[RequireSubscriptionFeature("feature_id")]` + `IAuthorizationHandler` reading `ISubscriptionEnforcementService.GetPlanFeaturesAsync`. Migrate 9+ inline gates (`SemanticIntelligence*`, `LlmController`, `FavoritesController`, `BoatListingDealsController`, `RecommendationController`, plus the **missing** ones on `BoatAIAnalysisController`). One error envelope (`402 SUBSCRIPTION_REQUIRED` with `suggestedPlan`).

### Theme E — Single plan-limits source of truth
Today: `SubscriptionPlanCatalog.cs`, `SubscriptionEnforcementService.PlanFeaturesConfig`, and `frontend/.../pricing/+page.svelte:95-99` all carry plan limits that **disagree** (e.g. Free maxAlerts: 3 vs 1 vs 1). Collapse to `SubscriptionPlanCatalog`; SPA pre-renders via `+page.server.ts` load.

### Theme F — HTTP→Streams architecture cleanup (CLAUDE.md "Master ↔ worker")
Master→worker HTTP is start/stop/test/registration only. Delete: `POST /api/scrapers/callback/status`, `POST /api/scrapers/callback/data`. Migrate: image vision pipeline (`ImageAnalysisShared.CallVisionServiceAsync`) from HTTP to `vision:requests` / `vision:results` streams with idempotency, DLQ, XAUTOCLAIM. Verify `PriceModelRetrainJob` CSV path is shared-volume — otherwise switch to multipart upload.

### Theme G — Stream consumer hardening
- `EnrichmentResultsConsumer`: add XAUTOCLAIM @ 60s (currently missing — PEL leaks on restart)
- `StreamMessageDispatcher`: uniform error semantics across all 7 dispatch branches (3 currently swallow `!Success`)
- `LearningRulePublisher`: outbox semantics so Redis blips don't drift .NET DB ↔ Python cache
- Optimizer broadcaster idempotency on retry
- Idempotency Redis-down metric so silent dual-delivery is visible

### Theme H — Notification delivery loop closure
Frontend never subscribes to `AlertEventReceived`; no `GET /api/notifications` endpoint exists. Backend pipeline (SendGrid, WebPush/VAPID, Twilio, outbox, digest, CF) is genuinely complete — the seam is broken. Two-fix recovery.

### Theme I — Secrets & config hygiene
- `appsettings.json` ships `User Id=sa;Password=YOURPASSWORD` templates — strip; require env/user-secrets
- `ConfigurationImportExport` ships Redis URLs with embedded creds — add `IConfigurationSecretRedactor`
- `LlmRequestLog` + `LlmServerHealthLog` unbounded growth — add retention hosted service
- `Quantize` `OutputFileName` lacks path traversal guards (admin-only but inconsistent with `DownloadFromUrl`)
- Activity stream `RequestId` GUID contract (or column → nvarchar)

### Theme J — UX completeness
- Comparison page URL state (currently sessionStorage-only — comparison cannot be shared)
- Multi-select filters (currently collapsed to first value at SPA edge)
- SPA enum sources from `EnumMetadataController` (currently hardcoded in `SpecsFilters.svelte`, `PerformanceFilters.svelte`)
- Favorites cross-tab via SignalR (currently desync until refresh)
- /app layout auth guard + redirect with returnUrl
- /app/globe routing + reduceMotion in voyage globe
- 17 native `confirm/prompt/alert` calls in admin — migrate to shared dialog
- Centralized toast surface (only 2 references SPA-wide)
- `/blog` is "Coming soon" placeholder — populate or hide

### Theme K — Test coverage uplift
- 50+ controller integration tests (currently 7 for 149 controllers)
- Auth integration test suite (currently zero)
- Stripe-configured E2E with Stripe test mode
- StreamMessageDispatcher unit tests (currently zero on the most load-bearing class)
- Journey share/snapshot tests
- E2E: remove the 38 silent-skip branches in `JourneySteps.cs` and similar elsewhere

### Theme L — Cross-system embedding parser audit (memory [[project_embedding_audit]])
Atlas was fixed; need to confirm `BoatSimilarityManager.cs:108`, `ClusterLineageAssigner`, recommendation rerankers, and every `_get_embedding` consumer in `scraper_service/services/vector/domain_writers.py` (15+ sites: 99, 183, 243, 346, 389, 435, 480, 510, 546, 593). Output: `docs/EMBEDDING_AUDIT.md`.

---

## Wave plan

Each wave is shippable on its own. Playwright is the gate between waves: a wave is "done" when its scenarios pass against the E2E stack via `./scripts/e2e-stack.sh test`. No wave's scope spills into the next.

### Wave 0 (in flight — preserved from prior session)
- **W0-1** T-0652 + T-0685 currency propagation pipeline (existing pending task #10)

### Wave 1 — STOP THE BLEEDING (P0 security, revenue, data integrity)
Target effort: **~7 dev-days**. Largest customer-visible risk reduction per hour.

| # | Task | Files | Effort | Deps |
|---|---|---|---|---|
| W1-1 | Pro+ gate on BoatAIAnalysisController (all 7 actions) | `Controllers/Boats/BoatAIAnalysisController.cs` | S | — |
| W1-2 | Webhook idempotency: `ProcessedStripeEvents` table + guard | `Controllers/Users/SubscriptionController.cs:524`, new entity + migration | S | — |
| W1-3 | Collapse two Stripe webhook paths; move missing events into single switch | `SubscriptionController`, `StripeWebhookHandler` (delete), `SubscriptionCheckoutService` | M | W1-2 |
| W1-4 | Implement `invoice.payment_failed` (status→past_due, notify, audit) | `SubscriptionCheckoutService.cs:436` | S | W1-3 |
| W1-5 | `SubscriptionLapseReconcileJob` (flips status=canceled on expiry) | new `Jobs/`, Hangfire registration | S | — |
| W1-6 | Admin-granted Pro: `Source` field + webhook skip OR real Stripe sub w/ 100%-off coupon | `AdminSubscriptionsController.cs:259`, `UserSubscription` migration | M | — |
| W1-7 | Refund FormatException fix (`int.Parse(GUID)` → drop) | `BillingAndUsageService.cs:422` | XS | — |
| W1-8 | Tax operator precedence fix `((tax ?? 0) / 100.0)` | `BillingAndUsageService.cs:87` | XS | — |
| W1-9 | `/api/billing/verify-session/{id}` + /checkout/success real verification | new controller action + `routes/checkout/success/+page.svelte` | S | — |
| W1-10 | ConfigurationImportExport: `IConfigurationSecretRedactor` strips URI userinfo | `ConfigurationImportExportManager.cs` + new redactor | S | — |
| W1-11 | ScraperHub + SemanticIntelligenceHub: delete client-invokable Send* RPC methods | `Hubs/ScraperHub.cs`, `Hubs/SemanticIntelligenceHub.cs` | M | — |
| W1-12 | RequestSemanticStatus returns real readiness | `Hubs/SemanticIntelligenceHub.cs:220` | XS | — |
| W1-13 | `Quantize OutputFileName` sanitization + path traversal guard | `Services/Llm/Managed/ModelFileLifecycle.cs:142` | XS | — |
| W1-14 | Public voyage snapshot: rate-limit policy + PII strip + view-counter to background queue | `JourneyShareController.cs:76`, `JourneySnapshotManager.cs:172` | M | — |
| W1-15 | UserBoatModelSubmissions `[AllowAnonymous]` → `[Authorize]` on write paths | `Controllers/Users/UserBoatModelSubmissionsController.cs:48` | XS | — |
| W1-16 | `appsettings.json` strip connection strings entirely — require env/user-secrets | `appsettings.json`, `Program.cs` startup validation | S | — |
| W1-17 | PriceModelRetrainJob: verify `/tmp` bind-mount across all 3 stacks OR switch to multipart upload | `docker-compose*.yml`, `PriceModelClient.RetrainAsync` | M | — |
| W1-18 | `UpdateScraperConfigs` admin endpoint → require SuperAdmin | `AdminDatabaseController.cs:241` | XS | — |
| W1-19 | `ScraperPythonController.GetPythonScraperHealth` → 503 on error | `Controllers/Scrapers/ScraperPythonController.cs:62` | XS | — |
| W1-20 | `PythonHealthController` → 503 on circuit-open / HttpRequestException | `Controllers/Health/PythonHealthController.cs:51` | XS | — |
| W1-21 | Delete `POST /api/scrapers/callback/status` + `/callback/data` (duplicate streams) | `ScraperAdminController.cs:80,106` | XS | — |

**Playwright gate W1:**
- Free user hits `/api/boats/{id}/ai-analysis/condition` → 402
- Replay webhook event twice → one row, one history entry
- Lapsed sub (CurrentPeriodEnd in past) → `LlmController` returns 402 after reconcile
- Refund flow returns calculated amount > 0
- Pro-granted-by-admin user → admin removes → next request 402
- `/checkout/success?session_id=fake` → "Session not found"
- Unauthed SignalR client tries `SendScraperStatusUpdate` → method not found
- Config export JSON contains no `[user]:[pass]@` URI segments
- Voyage public link: 100 concurrent GETs → ≥1 returns 429; payload has no `[A-Z][a-z]+\s+[A-Z][a-z]+` proper-noun pairs outside make/model
- POST to anonymous boat-model-submission endpoint → 401
- Backend with `appsettings.json` only and no env → startup throws clearly
- POST to `/api/scrapers/callback/status` → 404

---

### Wave 2 — Auth hardening
Target: **~6 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W2-1 | Password reset E2E: email URL carries `?token&userId&email`; SPA threads through; backend resolves user | S | — |
| W2-2 | Refresh token hashing + `RefreshTokenRecord` table + reuse detection + family revocation | L | — |
| W2-3 | JWT revocation list (`OnTokenValidated` Redis check by `jti`) | M | W2-2 |
| W2-4 | CSRF Bearer-bypass removal — validate `X-XSRF-TOKEN` on all `[Authorize]` writes | S | — |
| W2-5 | Admin 2FA reset → call `IMfaService.ForceDisableAsync` (deletes MfaSetup + clears Redis) | S | — |
| W2-6 | `/app/+layout.svelte` + `/app/+layout.ts` auth guard with `?redirect=` | S | — |
| W2-7 | OAuth callback: short-lived code → `/api/auth/oauth/exchange` (drop fragment tokens) | M | W2-2 |
| W2-8 | dev-session persists refresh token (currently silently broken) | XS | W2-2 |
| W2-9 | Login returns proper HTTP 400/401/403/429/500 (no 200+Fail) | S | — |
| W2-10 | RevokeOtherSessions honors `sn_session_id` cookie | S | — |
| W2-11 | `IAuthTokenIssuer` extraction (single source for the 4 token-mint call sites) | M | W2-2, W2-8 |
| W2-12 | MFA lockout Redis-only; drop row-state branches | M | — |
| W2-13 | Single `Configure<IdentityOptions>` block (delete duplicate) | XS | — |
| W2-14 | Admin password reset → audit row + transactional email to target user | S | — |
| W2-15 | Auth integration test suite (≥30 scenarios) | L | All above |
| W2-16 | MFA enrollment-state check on `/api/mfa/validate` | S | — |
| W2-17 | Login flow: `passwordPolicyService` on SPA reads from `/api/auth/password-policy` | S | — |
| W2-18 | `GET /api/mfa/required` always returns false (no user enumeration) | XS | — |

**Playwright gate W2:**
- Full password reset cycle works end-to-end against E2E stack
- Reuse of a consumed refresh token → 401 + family revoked + all other sessions ejected on next refresh
- Logout invalidates access token (next /api/auth/me → 401)
- Authenticated POST without X-XSRF-TOKEN → 403 CSRF_VALIDATION_FAILED
- Admin resets target's 2FA; target's next login skips MFA challenge
- Unauthenticated visit to `/app/dashboard` → /login?redirect=%2Fapp%2Fdashboard, after login lands on dashboard
- OAuth callback: tokens never visible in `window.location.hash`

---

### Wave 3 — Pro+ gating attribute + envelope sweep (cross-cutting mass-fix)
Target: **~5 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W3-1 | `[RequireSubscriptionFeature(string feature)]` + `IAuthorizationHandler` | S | — |
| W3-2 | Migrate 9 inline gates to attribute | S | W3-1 |
| W3-3 | `SubscriptionPlanCatalog` becomes single source; `SubscriptionEnforcementService.PlanFeaturesConfig` becomes projection | S | — |
| W3-4 | SPA hardcoded `defaultPlans` deleted; `pricing/+page.server.ts` loads from `/api/subscription/plans` | S | W3-3 |
| W3-5 | Backend envelope sweep (use Agent bulk-edit per [[feedback_use_agents_for_bulk_edits]]): 129 controller violations + 113 anonymous Ok(new {…}) | L | — |
| W3-6 | Frontend canonical client: adopt `apiService.getPaged<T>` everywhere; delete `_unwrap.ts`; convert 16 raw fetch sites | M | W3-5 |
| W3-7 | Delete 245 `response.success && response.data` defensive ladders | M | W3-5 |
| W3-8 | Delete favorites `data.Items || data.items` shape-branch ladder | XS | W3-5 |

**Playwright gate W3:**
- All paged endpoints return canonical envelope (snapshot test 30 endpoints)
- Frontend regression sweep — every list page in app loads with no console errors
- Pro+ revenue leak smoke: as Free, every gated endpoint returns 402 with envelope; as Pro+, all return 200

---

### Wave 4 — Streams + SignalR architecture
Target: **~6 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W4-1 | T-0686: move 5 controller broadcasts into stream consumers / background services | L | — |
| W4-2 | EnrichmentResultsConsumer: XAUTOCLAIM @ 60s for self-consumer-group | S | — |
| W4-3 | Image vision HTTP → Redis streams: `vision:requests` / `vision:results` + `vision:results:dlq` | L | — |
| W4-4 | Enrichment DLQ viewer + replay endpoint + `/admin/enrichment/dlq` SPA page (mirror `LlmActivityDiagnosticsController`) | M | — |
| W4-5 | Enrichment broadcaster targets user group, not Admins | S | — |
| W4-6 | Restore Polly retries on `IPythonScraperHttpClient` (the named "SendWithRetryAsync" currently has zero retries) | S | — |
| W4-7 | `StreamMessageDispatcher`: uniform `!Success` semantics; today 3 of 7 branches swallow | S | — |
| W4-8 | Wire `discovery` payload persistence (or document why log-only) | S | — |
| W4-9 | Unify Python `site_templates.py` with DB `ExtractionTemplates` (single source) | M | — |
| W4-10 | `LearningRulePublisher` hardening: outbox or escalate on Redis blip | M | — |
| W4-11 | Optimizer broadcaster idempotency (track `LastBroadcastDeactivatedAt`) | S | — |
| W4-12 | Typed hub DTOs everywhere — kill anonymous `{ ... }` payloads in `SemanticIntelligenceHub` and `SemanticBroadcaster` | M | — |
| W4-13 | `LlmRequestLog` + `LlmServerHealthLog` retention hosted service (configurable) | S | — |
| W4-14 | Reconciler steady-state orphan cleanup uses real `engineIdByContainer` lookup | S | — |
| W4-15 | `ManagedLlmInstanceController.Delete` wrap in try/catch + audit on fail | XS | — |
| W4-16 | `GetAvailableTools` driven by Python registry (not hardcoded 6-entry array) | S | — |
| W4-17 | Activity stream RequestId: enforce GUID at publisher OR widen column to nvarchar | S | — |
| W4-18 | Reconciler/idempotency Redis-down counters | S | — |
| W4-19 | `_COMPRESSION_THRESHOLD` to `ScraperServiceConfiguration` (flow via bootstrap) | XS | — |
| W4-20 | `StrategyLearner.forget(domain)` public method; remove private `_lock`/`_cache` access from anti-bot API | S | — |
| W4-21 | `PythonBootstrapController` error response sanitization (hide `ex.Message` behind trace ID) | S | — |
| W4-22 | Bound `/lifecycle/scrapers` (pagination or stream over Redis) | S | — |
| W4-23 | `SKLEARN_AVAILABLE = True` dead constant removed | XS | — |

**Playwright gate W4:**
- Kill backend mid-enrichment-batch, restart → XAUTOCLAIM reclaims; batch completes
- Kill python-scraper mid-vision; restart → vision stream redelivers; analysis lands
- Trigger enrichment failure exceeding max attempts → DLQ row visible in `/admin/enrichment/dlq`; click Replay → re-enters queue
- Force Redis blip during optimizer pass → DB consistency maintained
- New site template added via admin UI → next scrape uses it
- All managed-LLM admin actions audit-logged
- `LlmRequestLog` retention runs nightly; rows older than N days deleted

---

### Wave 5 — Notification/alert delivery loop closure
Target: **~3 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W5-1 | Wire `AlertEventReceived` SignalR handler on frontend (signalrService.svelte.ts) | S | — |
| W5-2 | `NotificationEventsController` — `GET /api/notifications` (paged) + per-event mark-read | S | — |
| W5-3 | `AlertHistoryPanel.svelte` real feed (delete "coming soon" stub) | S | W5-2 |
| W5-4 | `notificationStore.initialize()` calls W5-2 on mount | S | W5-2 |
| W5-5 | SignalR group canonicalization: `User_{aspNetUserId}` everywhere; refactor `RecommendationHub` and the mixed `user-{userId}` references | S | — |
| W5-6 | Apply silently-dropped rec filters: `MaxDistance`, `MaxTravelCost`, `IncludeSeasonalDeals`, `OnlyHighRated` | M | — |
| W5-7 | Recommendation feedback UI (like/dislike/click on cards) — `RecommendationCard/` components | S | — |
| W5-8 | Razor email template pack `(Kind × Severity)` with real deep-links; delete inline string interp | M | — |
| W5-9 | Email single-event CTA `href="#"` → real `/app/notifications/{id}` deep link | XS | W5-8 |
| W5-10 | NotificationDispatcher: queue-backed Python forwarding (drop `_ = Task.Run` fire-and-forget) | S | — |
| W5-11 | Recommendation cache keys: SHA256 hash instead of full JSON | S | — |

**Playwright gate W5:**
- Create BoatWatch → simulate price drop → bell badge increments live in open tab within 10s
- Log out, log back in → past matches visible in `/app/notifications`
- Toggle `OnlyHighRated` on recommendations → only items with score ≥75 returned
- Push subscribe → admin test push → OS notification fires
- Email digest body contains real deep links (not `href="#"`)

---

### Wave 6 — Marketplace UX completeness
Target: **~5 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W6-1 | Comparison URL state — `/app/comparison?ids=12,34` hydrates from URL | M | — |
| W6-2 | `RunSavedSearch` deserialize full `SearchCriteria` JSON; route through `IBoatListingSearchManager` | M | — |
| W6-3 | Multi-select filters end-to-end (drop `state.make[0]` collapse) | S | — |
| W6-4 | SPA `SpecsFilters`/`PerformanceFilters` consume `EnumMetadataController` via `enumStore` | S | — |
| W6-5 | Favorites SignalR fan-out (`NotificationHub.ReceiveFavoriteUpdated`) + cross-tab sync | M | — |
| W6-6 | Collapse duplicate filter-options endpoints (`/api/listings/filter-options` vs `/api/boats/filter-options`) | S | — |
| W6-7 | `boatStore.searchBoatListings` uses `apiService.getPaged` (drop bespoke unwrap) | S | W3-6 |
| W6-8 | `UpdateAlertFrequency` returns canonical envelope (not anonymous `{success,frequency}`) | XS | — |
| W6-9 | `PersistenceStage` reconciles `BoatListing.Year/Make/Model/LengthOverall/HullMaterial` after enrichment | M | — |
| W6-10 | New `ListingImage` sweep job (mirror `UnanalyzedBoatImageSweepJob`) | S | — |
| W6-11 | Replace `Notes.Contains("reduced")` heuristic with real price-delta in `DealAnalysisEngine.CalculateDealScore` | S | — |
| W6-12 | `ListingAnalysisSweepJob`: replace `Task.Delay` stagger with `IBackgroundJobClient.Schedule` offsets | S | — |
| W6-13 | `BoatEnrichmentController.GetUserId` accepts string `NameIdentifier` (drop `int.TryParse`) | XS | — |
| W6-14 | Boat-model submission endpoint hydration + UX after W1-15 auth requirement | S | W1-15 |

**Playwright gate W6:**
- `/app/comparison?ids=A,B` hydrates two listings into compare view
- Saved search with `Features=["bowThruster"]` + multi-make + geo: re-run yields filtered results matching direct search
- Multi-select makes + materials filter delivers union of options
- Toggle favorite in tab 1 → tab 2 badge updates within 2s
- Enrich a listing → `BoatListing.Make/Model/Year` reflects resolved match
- Price drop on tracked listing → deal score updates

---

### Wave 7 — Market intelligence honesty + analytics
Target: **~4 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W7-1 | Implement OR delete `/api/analytics/deals` (currently SPA calls non-existent endpoint w/ 404→underConstruction branch) | S | — |
| W7-2 | `MarketHotspotsService.MedianPrice` compute real median (or drop the field — no more UI lies) | S | — |
| W7-3 | `SeasonalInsightsService` switch hardcoded tables → real `MarketTrend` aggregates by region+season (fallback to table only when no data) | M | — |
| W7-4 | `GrowthForecast`: add `LowSignal` status when R² < 0.1; SPA shows "insufficient data" | S | — |
| W7-5 | `AdminAnalyticsController`: `GET /price-model/status` returning `{modelVersion, trainedAt, r2, mae, n_train}` | S | — |
| W7-6 | Add `PriceModelRetrainJob` to `WarmupAnalytics` synchronous fan-out (with hard timeout) | S | — |
| W7-7 | Wire `IPriceModelClient.PredictAsync` into `RecommendationPricingHelpers.CalculatePriceScoreAsync` (real ML→DealScore) | M | W1-17 |
| W7-8 | Add `OutlierCountMin` + `IsRepresentativeOnly` to `SegmentSearchQuery` | S | — |
| W7-9 | `DataQualityManager.GetQualityIssuesAsync` paging pushed to DB | S | — |
| W7-10 | `DealQualityMonitorJob` re-verify `WaitForLlmServiceAsync` necessity (likely vestigial) | S | — |
| W7-11 | `ListingDemandSnapshotJob.WeeklyViews` formula → named `DemandScoringPolicy` service + docs | S | — |
| W7-12 | `MarketController` ad-hoc envelopes → factories | S | — |
| W7-13 | `AnalyticsController.GetMarketAlerts` paging clamp ordering fix | XS | — |
| W7-14 | `WarmupAnalytics` async (202 Accepted) with progress polling | M | W7-6 |

**Playwright gate W7:**
- `/api/analytics/deals` returns data (not 404)
- Hotspot tooltip Median ≠ Average on listings with skewed prices
- Admin warmup: kick `PriceModelRetrainJob` → `modelVersion`/`r²` appear within ~2 min in admin band
- Deal score distribution shifts after wiring ML predictor (regression sample)
- Forecast on sparse data shows "insufficient data" badge

---

### Wave 8 — Voyage hardening + public surface
Target: **~4 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W8-1 | Push `boatId`/`threadKey` filter into `IJourneyEventCollector.CollectAsync` (18 collectors) — bulk-edit via agent | M | — |
| W8-2 | `AccountCreatedCollector` (or `User.JourneyStartedAt` column) — wires Dreaming stage | S | — |
| W8-3 | Story paragraph + insights stable when events truncate — query `MIN(Timestamp)` separately | S | — |
| W8-4 | `VoyageSnapshotCleanupService : BackgroundService` (6h cadence, 7d grace) | S | — |
| W8-5 | `IMemoryCache` on `JourneyManager.CollectAllAsync` (60s TTL, invalidate on broadcast) | S | — |
| W8-6 | `/voyage/public/[token]/+page.server.ts` SSR with OG/Twitter meta from snapshot | S | W1-14 |
| W8-7 | `JourneyShareController` doc/comment vs reality (HMAC sign OR rewrite comment) | S | — |
| W8-8 | Remove 38 tolerant-skip branches in `JourneySteps.cs` — assert real DOM | M | — |
| W8-9 | `JourneyShareController` + `JourneySnapshotManager` test suite (integration + unit) | M | — |
| W8-10 | `JourneyHeroGlobe.svelte`: respect `prefersReducedMotion` for GSAP leg tween | S | — |
| W8-11 | `JourneyEventType` enum: wire AccountCreated/FirstLogin OR remove from stage logic; drop other 12 unused | S | W8-2 |
| W8-12 | `VoyageSnapshotPayload` version stamp | XS | — |
| W8-13 | Cross-tab journey: SignalR fan-out + cross-tab `journeyStore` reconcile | S | — |

**Playwright gate W8:**
- `/app/voyage?boatId=B` returns events for boat B (today returns empty)
- New user no activity → "Dreaming" stage has date
- Snapshot expired by 8d → 404
- Public snapshot OG image preview renders in WhatsApp/Slack preview probe
- `Journey.feature` E2E: no `if count == 0 return` skips remain; tests assert real DOM
- 100 concurrent GETs to public token → ≥1 returns 429

---

### Wave 9 — Atlas polish + SEO
Target: **~3 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W9-1 | `GET /api/atlas/labs` + `/labs/{slug}` (with per-user state) | S | — |
| W9-2 | `lab/[slug]/+page.svelte`: drop hardcoded `LABS` map; consume W9-1 | S | W9-1 |
| W9-3 | `CodexEntryDto`: add `QuizSlug` + `HasQuiz` (drop `${slug}-quiz` string convention) | S | — |
| W9-4 | `RecordLabCompletionAsync`: clamp score `[0,100]` + sanity check | XS | — |
| W9-5 | Python `batch_store_atlas_embeddings`: return per-id results (drop "first N" assumption) | S | — |
| W9-6 | `IndexBatchNowAsync` stamps per-id, not by index (consume W9-5) | S | W9-5 |
| W9-7 | Atlas entry SEO: OG/Twitter/JSON-LD `Article` + `app/sitemap.xml/+server.ts` | S | — |
| W9-8 | DOMPurify in `renderWithGlossary` (community/LLM authoring future-proof) | S | — |
| W9-9 | E2E: Bosun ask, quiz grading, lab completion, progress (replace 33-line stub) | M | — |
| W9-10 | `EntryFigure.svelte` lazy slug→component map | S | — |
| W9-11 | Cross-system embedding-parser audit (memory [[project_embedding_audit]]) → `docs/EMBEDDING_AUDIT.md` | S | — |

**Playwright gate W9:**
- `/app/atlas/lab/<seeded-slug>` title/description come from DB
- Quiz launch from entry reader works for entries with `HasQuiz=true`
- Bosun ask returns citations linked to real entries
- Sitemap.xml lists all `Status=Published` codex slugs
- Embedding audit doc lands

---

### Wave 10 — Admin/config/health hardening + system polish
Target: **~4 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W10-1 | `AdminDatabaseController` anonymous envelopes → DTO records | M | W3-5 |
| W10-2 | `RescheduleJob`: implement (Hangfire `Schedule`) OR delete + drop UI button | S | — |
| W10-3 | Delete `ServiceCommunicationTestController` httpbin probes — replace with in-process Polly stress | S | — |
| W10-4 | `SystemJobsController` `SafeGet*Jobs` catch logging (no silent empty) | S | — |
| W10-5 | Admin role policy consistency: HUD + jobs + flags + incidents → single matrix | S | — |
| W10-6 | `AdminIncidentsController` severity by failure-count / repetition (not age) | S | — |
| W10-7 | `ScheduledJobPollerJob.HandleJobFailureAsync` dead-code fix (unreachable `Status=Failed`) | XS | — |
| W10-8 | `/admin/+layout.ts` SSR auth+role guard | S | — |
| W10-9 | Extend ConfigurationImportExport sections OR document coverage (currently 7 of 14) | S | W1-10 |
| W10-10 | `DashboardController` route → `/api/admin/dashboard` (or split user dashboard) | S | — |
| W10-11 | `AdminBoatNormalizationController.ComputeAsync` paginated + `runId`/progress | M | — |
| W10-12 | 17 native `confirm/alert/prompt` → shared dialog component | M | — |
| W10-13 | Centralized toast surface (currently 2 references SPA-wide) | S | — |
| W10-14 | `/blog` real content OR hide nav link | S | — |
| W10-15 | 18 empty catch blocks + 5 `// ignore` swallows reviewed/fixed | M | — |

**Playwright gate W10:**
- Admin clicks Reschedule → either reschedules (visible in next-fire-time) or button gone
- Admin force-fails Hangfire job → incident appears w/ Critical severity after 3 repetitions
- Admin role consistency: Moderator sees HUD + jobs + flags + incidents (or doesn't, but coherent)
- /admin direct visit as Free user → /app redirect (no flash of admin shell)
- Admin confirms destructive action via shared dialog (no native browser confirm())

---

### Wave 11 — Semantic + adaptive learning + LLM polish
Target: **~3 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W11-1 | `MinApplicationsBeforeDeactivation` promoted to `AdaptiveLearningConfiguration` row | S | — |
| W11-2 | `RuleId` empty-string warning log | XS | — |
| W11-3 | `Hubs/SemanticIntelligenceHub.cs:286` typed `RecommendationRequest` (drop round-trip JsonSerializer) | S | — |
| W11-4 | `Tool calling` discovery endpoint queries Python registry | S | W4-16 |
| W11-5 | Hangfire alarm: PriceModelRetrain skips <50 rows N consecutive times → Critical incident | S | — |
| W11-6 | EF `OnDelete` sweep (20 EntityTypeConfiguration files; explicit `SetNull`/`Restrict`/`Cascade` per relationship) | M | — |
| W11-7 | LLM provider-config startup validation (every `Enabled=true` provider's key resolves) | S | — |

**Playwright gate W11:**
- Optimizer threshold config knob takes effect within a cycle
- Tool registry discovery returns live tools (admin admin tool toggles screen)
- Startup logs identify missing provider keys (visible in container logs)

---

### Wave 12 — Test + observability uplift
Target: **~10 dev-days** (single largest wave — multi-week).

| # | Task | Effort | Deps |
|---|---|---|---|
| W12-1 | 50+ controller integration tests (Atlas, Market, Notifications, Search, Billing, Semantic, Configuration, LLM, Scheduling, Admin) | XL | — |
| W12-2 | `StreamMessageDispatcher` unit tests (each kind, compression, terminal cancel-key clear, malformed reject) | M | — |
| W12-3 | Stripe-configured E2E with Stripe test mode (env-gated `STRIPE_TEST_MODE=true`) | M | W1-3 |
| W12-4 | Auth integration test suite reinforce (overlap with W2-15) | M | W2-15 |
| W12-5 | Push notification end-to-end test (VAPID + WebPush real sub) | M | — |
| W12-6 | Idempotency Redis-down counter + Prometheus surface | S | — |
| W12-7 | Atlas + Voyage + Recs E2E suites without silent-skip | M | W8-8 |
| W12-8 | Idempotency consumer XAUTOCLAIM smoke test (kill backend mid-batch, restart, assert redelivery) | M | W4-2 |

**Playwright/observability gate W12:**
- Integration tests run on every PR
- Coverage report shows ≥70% on Controllers/, Services/, Managers/
- Prometheus shows non-zero idempotency-fail counter under simulated Redis blip

---

### Wave 13 — Marketing & UX polish
Target: **~2 dev-days**.

| # | Task | Effort | Deps |
|---|---|---|---|
| W13-1 | `/pricing` comparison table driven by backend (drop hand-coded `261-275`) | S | W3-3 |
| W13-2 | `SubscriptionStore` real DTO fields (no synthesized blanks) | S | — |
| W13-3 | Cancellation reason persisted to `SubscriptionHistory.Description` + Stripe metadata | S | — |
| W13-4 | Mobile responsive audit on `/app/voyage`, `/app/globe`, `/app/market-map` (DOM + Lighthouse) | M | — |
| W13-5 | Marketing OG/Twitter polish on all 10 public pages | S | — |
| W13-6 | `/blog` first 3 real posts OR remove from nav until launch | M | — |

---

## Sequencing / dependency graph

```
Wave 0 (in flight) — currency propagation
   │
   ▼
Wave 1 — STOP THE BLEEDING (parallelizable internally; ~7d if multi-tracked)
   │
   ├─► Wave 2 — Auth (independent)
   │
   ├─► Wave 3 — Pro+ + Envelope sweep (depends on W1 done for Pro+ context, runs alongside W2)
   │      │
   │      └─► Wave 5 — Notification loop closure (depends on W3-5 for envelope)
   │      │
   │      └─► Wave 6 — Marketplace UX (depends on W3 envelope)
   │
   ├─► Wave 4 — Streams + SignalR (parallel with W3)
   │
   ├─► Wave 7 — Market intel (depends on W1-17 PriceModel + W3 envelope)
   │
   ├─► Wave 8 — Voyage (depends on W1-14 PII fix)
   │
   ├─► Wave 9 — Atlas + SEO
   │
   ├─► Wave 10 — Admin polish (depends on W1-10 redaction layer)
   │
   ├─► Wave 11 — Semantic / Adaptive / LLM polish
   │
   └─► Wave 12 — Test + observability uplift (runs throughout but tracked separately)

Wave 13 — Marketing polish (runs late; depends on W3-3 plan catalog)
```

Critical path: W1 → W2 → W3 → W5 + W6 → W12 (auth + envelope + delivery loop + UX + tests). Total ~6 weeks single-developer; ~3 weeks with parallel agents on bulk-edit tasks.

---

## Total scope

- **~120 numbered remediation tasks** across 13 waves
- Verified file:line specifics for ~95% of tasks
- Each wave Playwright-gated before next begins
- No "out of scope" sections — per [[feedback_no_scope_cuts_full_impl]]

---

## Open questions for user

These call for product/operator decisions I shouldn't make alone:

1. **OAuth code-exchange (W2-7)** — Are non-SPA Bearer-API clients in scope (other than Python)? If yes, CSRF tightening (W2-4) needs an allowlist; if no, drop fragment-token pattern entirely.
2. **Admin-granted Pro (W1-6)** — Pick: (a) issue real 100%-off Stripe sub, OR (b) `Source='admin_grant'` column + webhook-skip path. (a) is cleaner long-term; (b) is faster.
3. **`appsettings.json` strip credentials (W1-16)** — Confirm dev-onboarding flow can produce these via `dev.sh` (env injection) so first-run still works.
4. **`/api/scrapers/callback/*` deletion (W1-21)** — Confirm no external system POSTs there besides Python's `_callback_proxy.py`.
5. **`ServiceCommunicationTestController` httpbin probes (W10-3)** — Confirm safe to delete (no SPA link found, but verify no docs/runbook references).
6. **Anonymous boat-model submission (W1-15)** — Product decision: is "browse + suggest a model without signing up" a real funnel, or is the friction acceptable?
7. **Subscription downgrade-to-free path (cross-wave)** — Today there's only Cancel. Add explicit downgrade endpoint, or keep cancel-only?
8. **`/blog` (W13-6)** — Three real posts or hide until launch?

---

## Risks

- **Wave 3 envelope sweep** is the highest-blast-radius change. Sequence: backend envelope wrap **first** (additive — keeps `data:T` inside `ApiResponse.Data`), frontend canonical-client sweep **second**, defensive-ladder deletion **third**. Otherwise SPA breaks while backend changes.
- **Refresh-token hashing migration (W2-2)** invalidates every active session. Decide: one-time hash existing plaintext OR force global re-login.
- **Two Stripe customers collapse (W1-3 + W1-6)** requires Stripe-side merge for users with payment history on the wrong customer.
- **Image vision streams migration (W4-3)** is a wire-protocol break: requires Python + .NET shipped together.
- **Embedding parser cross-audit (W9-11)** may surface bugs outside atlas; budget for follow-up tickets if it does.
- **JourneyEvents truncation rewriting voyage origin (W8-3)** affects every existing user's "voyage cast off in {month}" copy — communicate to users or version-stamp.

---

## Execution model

- Track each wave's tasks as `TaskCreate` entries with W<wave>-<n> in the description; mark `in_progress` when started, `completed` when its acceptance criteria pass.
- Per [[feedback_no_tests_unless_asked]]: don't run tests during implementation; user kicks the Playwright gate at end of each wave.
- Per [[feedback_use_agents_for_bulk_edits]]: Wave 3 envelope sweep and Wave 8 collector-filter push use agents for mechanical edits.
- Per [[feedback_no_agents_for_review]]: code review of each wave is direct context reads, no agents.
- Per [[feedback_commit_style]]: `git add -A` + direct commit; no co-author lines.
- Per [[feedback_do_migrations]]: migrations land via `dotnet ef database update` from within stack; not handed back to user.
- Per [[feedback_one_stack_at_a_time]]: stop dev stack before E2E gate runs.

---

**Ready to execute. Awaiting green light on:**
- Open questions 1–8 above
- Wave ordering (current default: 0 → 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10 → 11 → 12 → 13; can re-sequence within constraints)
- Any wave scope adjustments
