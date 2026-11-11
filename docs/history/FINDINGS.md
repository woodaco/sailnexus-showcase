# FINDINGS — SailNexus elevation cycle 1 (Phase 0 synthesis)

HEAD `2c494650` · synthesized 2026-09-13 from recon A, B, C, C-part, D, E, F, G, H (+H-part-di-orphans, H-part-routes-*), I, J1, J2, K (ledger re-verification), ns-backlog.jsonl, autonomy/BACKLOG.md. FIND-069…076 and the K-derived Dropped rows were added by the orchestrator after reviewing K against the code. Every P0/P1 below was opened at the cited lines by the synthesis agent.

## Summary

| id | title | sev | kind | flows | conf |
|---|---|---|---|---|---|
| FIND-001 | Scraper config/control write endpoints authorize any signed-in user | P0 | hardening | F10, F3 | high (verified) |
| FIND-002 | Client-invokable SignalR hub methods allow event spoofing | P0 | hardening | F4, F5, F10 | high (verified) |
| FIND-069 | OAuth link-callback links an attacker's external login to any user id (account takeover) | P0 | hardening | F2 | high (verified) |
| FIND-003 | Web Push opt-in never reaches the backend (`/push/*` lacks `/api`) | P1 | correctness | F4 | high (verified) |
| FIND-004 | Python cancel acknowledgement posts to a non-existent route | P1 | correctness | F10 | high (verified) |
| FIND-005 | Prices render hardcoded `$` regardless of listing currency | P1 | correctness | F3, F5 | high (verified) |
| FIND-006 | "Recent Price Drops" deals sort silently ignored | P1 | correctness | F5, F3 | high (verified) |
| FIND-070 | Moderator role can trigger, retry and delete Hangfire jobs | P1 | hardening | F12, F10 | high (verified) |
| FIND-007 | API envelope contract violated (anonymous bodies, raw ModelState/ProblemDetails) | P2 | correctness | F10, F11, F12 | high (verified sample) |
| FIND-008 | Frontend swallows errors (85 empty catches in signalrService) | P2 | hardening | F4, F5, F10 | high (verified) |
| FIND-009 | .NET swallowed exceptions incl. DLQ delivery-count and unread enrichment DLQ | P2 | hardening | F10, F3 | high (verified E-02) |
| FIND-010 | Python broad `except … pass` in runtime paths | P2 | hardening | F10, F3 | med |
| FIND-011 | Fire-and-forget tasks without observed failures (.NET) | P2 | hardening | F10, F11 | med |
| FIND-012 | Production code branches on test flags / `IsEnvironment("Testing")` | P2 | hardening | F10, all | high (verified) |
| FIND-013 | CI/deploy safety net: E2E red, commits undeployed, no health gate, `sudo -n … \|\| true` | P2 | safety-net | all | med (sudo verified) |
| FIND-014 | No options validation at startup (0 `ValidateOnStart`) | P2 | hardening | all | high (verified) |
| FIND-015 | SSRF: GCP metadata path prefix never matches (case bug) | P2 | hardening | F10 | high (verified) |
| FIND-016 | `ex.Message` leaked in 500 responses (LLM admin controllers) | P2 | hardening | F11 | high (verified) |
| FIND-017 | SignalR broadcasts / DB writes from HTTP handlers and hubs | P2 | hardening | F4 | high |
| FIND-018 | Raw `fetch()` bypasses apiService (CSRF/auth/envelope) | P2 | hardening | F2, F3, F1 | high |
| FIND-019 | Scraper run completion never pushed; `scraper:progress` unread | P2 | flow-completion | F10 | high (verified) |
| FIND-020 | Admin stores drop totalCount — silent truncation | P2 | correctness | F10, F11 | high |
| FIND-021 | Pagination UI for scrapers list and adaptive-learning profiles | P2 | flow-completion | F10, F11 | high |
| FIND-022 | Destructive/sensitive actions lack proper confirmation | P2 | hardening | F2, F6 | high (verified) |
| FIND-023 | Admin "Edit Plan" dialog wired to a deliberate 501 | P2 | flow-completion | F12 | high (verified) |
| FIND-024 | Placeholder values presented as real data | P2 | correctness | F10, F5, F8, F3 | high (H-04 verified) |
| FIND-025 | Missing empty/error states on user and admin pages | P2 | flow-completion | F5, F9, F10 | high |
| FIND-026 | Hangfire poller full-scan every minute; 25 jobs allow concurrent execution | P2 | hardening | F10 | high (verified) |
| FIND-027 | Unbounded queries, N+1, tracking on read paths | P2 | hardening | F3, F10 | med |
| FIND-028 | Sync-over-async, uncancelled work, HttpClients without timeouts | P2 | hardening | F10, F11 | med |
| FIND-029 | Test theater on named effects / mocked SUT | P2 | safety-net | F10, F11, F3 | high |
| FIND-030 | Core-flow E2E scenarios quarantined (@ignore/@flaky) | P2 | safety-net | F2, F4, F5, F8, F10 | high |
| FIND-031 | E2E seed/stub gaps keep adaptive-learning, LLM-health, recommendation scenarios off | P2 | safety-net | F11, F5 | high |
| FIND-032 | Critical classes untested (billing checkout, MFA, search, SignalR client) | P2 | safety-net | F2, F3, F6, F10 | med |
| FIND-033 | Security regression tests absent (hub/admin authz rules, ownership, OAuth, card fields) | P2 | safety-net | F2, F4, F6, F12 | high |
| FIND-034 | API/type contract regression tests absent | P2 | safety-net | all | high |
| FIND-035 | Alert matchers and alert UI components untested | P2 | safety-net | F4 | high |
| FIND-036 | Dedup scoring diverged between .NET and Python | P2 | correctness | F3, F10 | med |
| FIND-037 | Default scraper-configuration seed never runs | P2 | correctness | F10 | med (verified no caller) |
| FIND-038 | Public pages have no footer — Terms/Privacy unreachable | P2 | flow-completion | F1 | high |
| FIND-039 | `searchBoats` has no AbortSignal — stale results race | P2 | correctness | F3 | high |
| FIND-040 | Whole `/api/auth` prefix CSRF-exempt | P2 | hardening | F2 | med |
| FIND-071 | OAuth callback stores access and refresh tokens in localStorage | P2 | hardening | F2 | high (verified) |
| FIND-072 | Raw email addresses in Information-level logs | P2 | hardening | F2, F12 | high |
| FIND-073 | Image uploads validated by extension and size only | P2 | hardening | F7 | high |
| FIND-074 | Committed Testing JWT key and security-off config with no boot guard | P2 | hardening | all | high |
| FIND-041 | Dead DI registrations and never-hosted services | P3 | cleanup | F10, F11 | med |
| FIND-042 | Unit-test tickets targeting the dead DataQuality stack | P3 | safety-net | F10 | high |
| FIND-043 | Caller-less controllers/routes and parallel `/api/listings` twins | P3 | cleanup | F10, F11, F3 | med |
| FIND-044 | Frontend methods calling non-existent backend routes | P3 | cleanup | F10 | high (B-27 verified) |
| FIND-045 | Dead Python modules, callback constants, SignalR constants, n8n stub | P3 | cleanup | F10 | high (B-17 verified) |
| FIND-046 | Dead DbSets (sampled 14/195) | P3 | cleanup | — | med |
| FIND-047 | Retired feature-flag remnants | P3 | cleanup | F11 | high |
| FIND-048 | Byparr migration left FlareSolverr identifiers everywhere | P3 | cleanup | F10 | high (counted) |
| FIND-049 | Layering violations (controllers→DbContext/repos, repos→services, service locator) | P3 | cleanup | all | high |
| FIND-050 | God classes and oversized files | P3 | cleanup | all | high |
| FIND-051 | Long functions | P3 | cleanup | F10, F3 | high |
| FIND-052 | Wide signatures and boolean flag parameters | P3 | cleanup | F6, F11 | high |
| FIND-053 | Duplicated logic across .NET / Python / frontend | P3 | cleanup | F3, F5, F10, F11 | high |
| FIND-054 | Primitive obsession and implicit temporal/string coupling | P3 | cleanup | F3, F10 | med |
| FIND-055 | Fallback defaults masking misconfiguration | P3 | hardening | F10, F12 | med |
| FIND-056 | Python `raise` without `from` loses causes | P3 | cleanup | F10 | high |
| FIND-057 | Weak tests (Verify-only, no-throw, not-None, test try/except, real sleeps) | P3 | safety-net | F10, F11 | med |
| FIND-058 | Test infrastructure waste and drift | P3 | safety-net | — | high |
| FIND-059 | Market-intelligence managers/tabs untested | P3 | safety-net | F5 | high |
| FIND-060 | Frontend stores/utilities untested | P3 | safety-net | F3, F4, F11 | high |
| FIND-061 | Python pure-function/processor unit tests missing | P3 | safety-net | F10 | high |
| FIND-062 | App routes unreachable from navigation; pending admin menu items | P3 | flow-completion | F3, F5, F7 | high |
| FIND-063 | 131 build warnings + 1 a11y warning | P3 | cleanup | — | high |
| FIND-064 | robots.txt missing; sitemap STATIC_ROUTES incomplete | P3 | new-value | F1 | high |
| FIND-065 | Alert CRUD SignalR broadcast contract | P3 | new-value | F4 | high |
| FIND-066 | Admin-granted Pro: fake `admin_*` Stripe ids, no audit-log entry | P3 | correctness | F6, F12 | high |
| FIND-067 | Documentation drift | P3 | cleanup | — | high |
| FIND-075 | Latent authorization footguns (class-level AllowAnonymous, implicit auth, dev CORS, raw-SQL primitive) | P3 | hardening | F3, F7 | high |
| FIND-076 | Adaptive Learning Events tab renders `[object Object]` | P3 | correctness | F11 | high |
| FIND-068 | Root clutter, untracked files, root build shim | cosmetic | cleanup | — | high |

**Counts by severity:** P0 3 · P1 5 · P2 38 · P3 29 · cosmetic 1 · **total 76**
**Counts by kind:** hardening 25 · cleanup 18 · safety-net 13 · correctness 12 · flow-completion 6 · new-value 2

## Gate baseline

Copied from recon A (`.elevation/recon/gates/*.log`); key totals re-read from the logs.

| Gate | Scope | Exit | Wall | Result |
|---|---|---|---|---|
| dotnet-build | `dotnet build` | 0 | 52.2s | 0 errors, **131 warnings** (CS8602 62, CS8601 62, CS1998 42, CS8604 24, CS8625 18, CS8620 8, CS8600 8, CS0414 8, CS8603 6, EF1002 4, NU1503 2, CS8714 2, CS8621 2, CS8619 2, CS7095 2, CS0219 2) |
| dotnet-test | `Category!=Integration&Category!=Database&Category!=E2E` | 0 | 56.6s | Tests.Unit **4549/4549**; Tests.Frontend **167/167** |
| npm-build | `npm run build` | 0 | 68.2s | success |
| svelte-check | `npm run check` | 0 | 39.6s | 8261 files, **0 errors, 1 warning** (a11y autofocus `ClusterDetailHeader.svelte:203`) |
| vitest | `npm test -- --run` | 0 | 28.7s | 166 files, **4160 tests** |
| pytest | scraper_service | 0 | 24.7s | **6419 passed, 22 skipped, 4 xfailed**, 28 warnings |
| e2e | — | — | — | **skipped** |

- Top warning files: JwtTokenServiceTests 16, ConfigurationImportExportManager 16, BoatListingSearchManager 14, MemoryCacheServiceTests 12, ScraperTemplateManager 12, BoatSeeder 12, SemanticClusterItemRepository 10.
- CI (per A): run 34773335801 red — E2E jobs only, DNS failure (`deb.debian.org`) in Docker build. `deploy-local` last fired 09-07 10:03; `9e3bef5e`, `2c494650` undeployed.
- Test inventory (per C): .NET unit 175 files / 3,504 methods; integration 16 / 78; pytest 178 / 6,211; vitest 166 / 4,101; E2E 80 features / 819 scenarios (@flaky 14, @ignore 12 tag-lines, @wip 4), 1,653 step defs.

## P0

### FIND-001 — Scraper config/control write endpoints authorize any signed-in user
- **What:** Scraper CRUD, bulk, and start/stop/pause actions carry only a class-level bare `[Authorize]`; no role attribute, no fallback policy or global AuthorizeFilter exists. Any registered user can edit, delete or bulk-delete every scraper configuration and stop/start/pause workers.
- **Where:** `Controllers/Scrapers/ScraperManagementController.cs:24-26` (class), `UpdateScraper :162-163`, `DeleteScraper :186-187`, `BulkOperation :201-205` (Delete case in loop ~:268-272), also Clone :337, Toggle :368, Test :388, ForceReset :521 (`CreateScraper :141` gated only by `RequireSubscriptionFeature`, i.e. paid, not admin); `Controllers/Scrapers/ScraperAdminController.cs:19`, start :80, stop :108, pause :135 (only demo-session :38 has Roles); `Controllers/Scrapers/ScraperPythonController.cs:22`, start :113, stop :137, stop-all :308, pause-all :343, resume-all :366. `Program.cs:418-457` defines role policies but no FallbackPolicy.
- **Why it matters:** One free account can wipe the ingestion configuration or halt all scraping — production data pipeline outage and data loss.
- **Blast radius:** F10 (admin scraping), downstream F3/F4/F5 (no new listings, alerts, market data); ScraperConfigurations table.
- **Confidence:** high — verified all cited lines and absence of a global policy (rg). Live callers: `scraperStore.svelte.ts:342,384,430,719`, `apiService.ts:3338,4192-4207`. `ScraperPythonController` has zero frontend callers (`rg python-workers` → 0), matching H-64.
- **Source:** observed: F-01, F-02, F-03, H-64
- **Severity:** P0
- **Kind:** hardening
- **Depends:** —
- **Note:** Fix is `[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]` (never AllowAnonymous); for caller-less `ScraperPythonController` and the unreferenced `ScraperAdminController` start/stop/pause, deletion is the preferred fix — re-verify callers before deleting (see FIND-043).

### FIND-002 — Client-invokable SignalR hub methods allow event spoofing
- **What:** Public hub methods that broadcast to all clients, arbitrary user groups, or admin groups have no role or ownership check, so any authenticated client can invoke them and inject fake price updates, recommendations, notifications and job updates.
- **Where:** `Hubs/PriceUpdateHub.cs` (class `[Authorize]` :16 only) — `SendPriceUpdateToBoat :166`, `SendMarketTrendUpdate :178`, `BroadcastPriceUpdate :190` (Clients.All), `BroadcastMarketTrendUpdate :202` (Clients.All), `NotifyPriceChange :214`, `NotifyMarketTrend :253`, `BroadcastMarketAlert :297`, `NotifyPriceRangeAlert :392`, `NotifyLocationPriceAlert :410`, `ProcessBatchPriceUpdates :539`; `Hubs/RecommendationHub.cs` — `SendPersonalizedRecommendations :133` (writes cache for arbitrary userId), `BroadcastMarketTrends :155`, `NotifyNewRecommendations :161` (any `User_{userId}`), `SendScoreUpdate :171`, `NotifyDealQualityChange :182`, `BroadcastSeasonalInsights :192`, `NotifySimilarBoatsFound :198`; `Hubs/NotificationHub.cs:482` `SendScraperNotification`; `Hubs/SchedulingHub.cs:294` `SendBatchJobUpdates` (to `AdminScheduling`).
- **Why it matters:** Phishing-grade fake notifications/price drops delivered to every user, poisoned recommendation cache, forged admin job telemetry.
- **Blast radius:** F4 (alerts/notifications), F5 (market intel), F3 (recommendations), F10 (admin scheduling).
- **Confidence:** high — verified bodies. Hub conflict resolved: NotificationHub 6/7 closed via inline `IsInRole`/ownership checks (:211,229,247,390,413,436,459,589,626,661,684) — only :482 open (H8-05 missed it); SchedulingHub `JoinAdminSchedulingGroup :106-109` gated; `LeaveAdminSchedulingGroup :129` is **not** a vulnerability (only removes the caller's own connection); `SendBatchJobUpdates :294` open; PriceUpdateHub and RecommendationHub fully open (F matrix correct).
- **Source:** observed: F-05, F-06, F-07, F-08, H8-05 · ns-backlog:ns-37b6128243c85cc2 (#14), ns-a91963e336b7e45f (#12), ns-3c44b7a7ede468c0 (#10, LIVE-DRIFTED: only :482), ns-2a4d899b59e000e9 (#16, LIVE-DRIFTED: :294) · ledger T-0675
- **Severity:** P0
- **Kind:** hardening
- **Depends:** — (broadcast methods should move to server-side broadcasters per stream-consumer rule; delete from hubs rather than gate where no client legitimately calls them)

### FIND-069 — OAuth link-callback links an attacker's external login to any user id
- **What:** `link-callback` is `[AllowAnonymous]` and takes the target account from the unsigned `?userId=` query. The only ownership check is skipped when the request carries no bearer token (a top-level browser navigation never does), and `LinkToExistingUserAsync` checks only that the external identity isn't owned by someone else — never that the caller owns `aspNetUserId`. No email match is required.
- **Where:** `Controllers/Users/AuthOAuthController.cs:315-316` (challenge bakes userId into the RedirectUri query), `:321-339` (callback, guard at :336), `:357`; `Services/Users/OAuthSignInService.cs` `LinkToExistingUserAsync` (FindByIdAsync → FindByLoginAsync → AddLoginAsync).
- **Why it matters:** An attacker completes OAuth with their own Google account in their own browser, edits the callback URL to `userId=<victim>`, and their Google login is added to the victim's account; they then sign in as the victim with Google. Precondition: the victim's ASP.NET user id (a GUID) — exposure of user ids through any response lowers the bar to zero; treat as unauthenticated account takeover.
- **Blast radius:** F2 and every flow behind login; all accounts incl. admins.
- **Confidence:** high — orchestrator read the callback, challenge and link service at HEAD.
- **Source:** ledger T-0665 (K: LIVE) · related FIND-033 (#89 AuthOAuthController tests)
- **Severity:** P0 · **Kind:** hardening · **Depends:** —
- **Note:** fix binds the link to a server-side, single-use state (protected AuthenticationProperties item or data-protected state token created in `link-challenge` for the authenticated user) and makes the callback ignore any query `userId`; never widen AllowAnonymous or add an exemption.

## P1

### FIND-003 — Web Push opt-in never reaches the backend
- **What:** `pushService.svelte.ts` calls `/push/public-key`, `/push/subscribe`, `/push/unsubscribe`, `/push/test` without the `/api` prefix; apiService prepends `API_BASE_URL` which is `''`, so every call hits the SPA (`nginx location /`, Vite proxies only `/api`). A correct parallel implementation exists in apiService but is not used.
- **Where:** `frontend/src/lib/services/pushService.svelte.ts:87,126,157,170,180`; `frontend/src/lib/services/apiService.ts:2042` (url build), `:3445-3469` (correct `/api/push/*` twins); `frontend/src/lib/config.ts:8-23`; `frontend/vite.config.ts:19-20`; backend `Controllers/Notifications/PushSubscriptionController.cs:19` `[Route("api/push")]`; mounted at `routes/app/settings/sections/NotificationsSection.svelte:6,56`.
- **Why it matters:** Users enabling browser push in Settings get a failure (or silent no-op); push alerts — a promised channel — never work.
- **Blast radius:** F4.
- **Confidence:** high — verified; B-26 under-reported (only :170/:180), all five calls are affected. Not exercised at runtime.
- **Source:** observed: B-26
- **Severity:** P1
- **Kind:** correctness
- **Depends:** — (delete the duplicate, route through the apiService methods — no parallel implementation)

### FIND-004 — Python cancel acknowledgement posts to a non-existent route
- **What:** `CallbackEndpoints.ACKNOWLEDGE_CANCEL = "/api/python-scraper/runs/{run_id}/acknowledge-cancel"` but the only handler is `api/scrapers/lifecycle/runs/{runId:int}/acknowledge-cancel`; the call 404s and is logged as a warning.
- **Where:** `scraper_service/constants/callback_endpoints.py:26`; `scraper_service/integrations/aspnet_client_pkg/scraper_lifecycle.py:36-53`; caller `scraper_service/engines/session_manager.py:240-242`; `Controllers/Scrapers/ScraperLifecycleController.cs:28,69-76`.
- **Why it matters:** `AcknowledgeCancellationAsync` never runs, so cancelled runs stay in the cancelling state until stale-run cleanup or a manual force-cancel; operators see stuck runs.
- **Blast radius:** F10; ScraperRuns status, cancellation key lifecycle.
- **Confidence:** high — verified both ends.
- **Source:** observed: B-16, H-61
- **Severity:** P1
- **Kind:** correctness
- **Depends:** —

### FIND-005 — Prices render hardcoded `$` regardless of listing currency
- **What:** `formatPriceCompact(price)` hardcodes `$` and takes no currency; DealCard wraps it without currency; boat detail and model-listings pages call `formatPrice(listing.price)` without currency.
- **Where:** `frontend/src/lib/utils/boat.ts:69`; `frontend/src/routes/app/deals/_components/DealCard.svelte:38-40,99,103`; `frontend/src/routes/app/boats/[id]/+page.svelte:823`; `frontend/src/routes/app/boat-listings/[id]/+page.svelte:312,349,519`. Related duplication: `types/boat.ts:1038-1056` vs `types/subscription.ts:411-416` (D-03).
- **Why it matters:** EUR/GBP boats show wrong-currency prices and $/ft — misleading pricing on a marketplace aggregator.
- **Blast radius:** F3, F5.
- **Confidence:** high — boat.ts:69 and DealCard verified by synthesis; page sites verified by J1.
- **Also:** the user's saved display-currency preference is never read (`frontend/src/routes/app/settings/+page.svelte:77,224,293` persists it; `rg displayCurrency frontend/src` → 0); `lib/components/recommendations/RecommendationCard.svelte:194,462,464` also formats without currency.
- **Source:** ns-backlog:ns-37588c6c81c45fea (#11), ns-a9c9426c1fa17d35 (#28); observed: D-03, I-99 · ledger T-0647, T-0652, T-0685 (K: LIVE-DRIFTED)
- **Severity:** P1
- **Kind:** correctness
- **Depends:** —

### FIND-006 — "Recent Price Drops" deals sort silently ignored
- **What:** The deals page offers sort value `recentPriceReduction`; `SearchFilterService` has no matching sort-key constant or switch arm, so the request falls through to the default ordering.
- **Where:** `frontend/src/routes/app/deals/+page.svelte:128`; `Services/Search/SearchFilterService.cs:21-34` (constants), `:247-252` (`ApplySorting` switch).
- **Why it matters:** Users pick a sort and get different ordering with no signal — broken promise on a core discovery control.
- **Blast radius:** F5, F3.
- **Confidence:** high — verified UI option and absent key (default-arm behavior per J1/AUDIT_V3).
- **Source:** ns-backlog:ns-7e59968f5b153dec (#18); residual of ns-f5d13f9a029c9474 (#1)
- **Severity:** P1
- **Kind:** correctness
- **Depends:** —

### FIND-070 — Moderator role can trigger, retry and delete Hangfire jobs
- **What:** `SystemJobsController` is gated only at class level to Admin, SuperAdmin **or Moderator**; no method narrows the state-changing verbs.
- **Where:** `Controllers/Admin/SystemJobsController.cs:17` (class attribute), `POST trigger :88`, `POST {jobId}/retry :116`, `DELETE {jobId} :160`.
- **Why it matters:** A content-moderation account can delete or fire platform-wide recurring jobs (scrapes, billing reconcile, cleanup) — privilege beyond the role's purpose; one compromised moderator halts or floods background processing.
- **Blast radius:** F12, F10; Hangfire recurring jobs.
- **Confidence:** high — orchestrator verified the attribute and action list.
- **Source:** ledger T-0633 (K: LIVE; K suggested P0 — ranked P1 because the actor is an authenticated staff role)
- **Severity:** P1 · **Kind:** hardening · **Depends:** —

## P2

### FIND-007 — API envelope contract violated
- **What:** ~151 anonymous-object response bodies across ~40 controllers; model-validation 400s return raw `ModelState` (`SuppressModelStateInvalidFilter = true` + hand-rolled `BadRequest(ModelState)`, no `InvalidModelStateResponseFactory`); `Problem()` returns; bare `ActionResult<List<T>>` actions.
- **Where:** e.g. `Controllers/Scrapers/ScraperPythonController.cs:120-133`; `ScraperManagementController.cs:148`; `Extensions/ValidationExtensions.cs:36`; `Program.cs:120-126` (ProblemDetails); `ScraperPythonController.cs:238`, `ScraperRunController.cs:283,326`, `SystemJobsController.cs:129,139`; bare lists `LlmServerOperationsController.cs:131`, `UrlExclusionRuleController.cs:139`, `LlmProviderPythonController.cs:50`, `ModelTypeRouteController.cs:118`, `UrlClassificationController.cs:80,96`.
- **Why it matters:** SPA must special-case shapes; errors surface as blank/undefined states; typed clients drift.
- **Blast radius:** mostly F10, F11, F12.
- **Confidence:** high (samples verified).
- **Source:** observed: E-12, E-15
- **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-008 — Frontend swallows errors
- **What:** 85 empty-bodied `catch {}` blocks in the SignalR client (report counted 76); ~500 further heuristic silent catches in stores/pages.
- **Where:** `frontend/src/lib/services/signalrService.svelte.ts` (e.g. :405-407); `frontend/src/lib/stores/*.svelte.ts`, admin/app `+page.svelte`.
- **Why it matters:** Realtime handler failures vanish; users see stale UI with no error.
- **Blast radius:** F4, F5, F10.
- **Confidence:** high for signalrService (verified count), low for the ~500 heuristic leads.
- **Source:** observed: E-22, E-23 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-009 — .NET swallowed exceptions incl. DLQ path
- **What:** `GetDeliveryCountAsync` `catch { return 0; }` means poison messages never reach the DLQ threshold when XPENDING fails; empty catch in container lifecycle; health probe swallow; 11 swallow sites in backup storage; `enrichment:results:dlq` written but never read or exposed.
- **Where:** `Services/Scrapers/ScraperStreamConsumerService.cs:298-316`; `DockerContainerLifecycle.cs:35`; `LlmServerHealthProbe.cs:129-132`; `BackupStorage.cs` (11 sites); `Services/Enrichment/EnrichmentResultsConsumer.cs:199-210`.
- **Why it matters:** Poison messages loop or disappear; backup/probe failures invisible to operators.
- **Blast radius:** F10, F3.
- **Confidence:** high (E-02 verified), med others.
- **Source:** observed: E-01, E-02, E-03, E-04, H-57 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-010 — Python broad `except … pass` in runtime paths
- **What:** 82 broad-except-pass sites incl. `main.py:663,1112,1132`, `worker.py:174,487,688,801`, `cancellation/poller.py:115`; `enrichment_stream_consumer.py:463,489,502,532` `except TimeoutError: pass`; 363 `except: logger.debug` in ML/adaptive; unobserved `create_task` at `server_health/monitor.py:634`.
- **Why it matters:** Worker/cancellation failures hidden from logs at default level; stuck runs without cause.
- **Blast radius:** F10, F3.
- **Confidence:** med (report grep, not line-verified).
- **Source:** observed: E-10, E-11, E-21 (82-site census) · ledger T-0471 (pattern re-observed by E)
- **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-011 — Fire-and-forget tasks without observed failures (.NET)
- **What:** `Task.Run` without await/observation and detached consumer loops; 25+ broadcaster calls not traced for self-containment.
- **Where:** `BatchDatabaseProcessor.cs:130,166,189,212`; `Services/Llm/Observability/LlmActivityStreamConsumerService.cs:95-97`; Atlas broadcaster sites (E-26).
- **Why it matters:** Exceptions lost; loops die silently.
- **Blast radius:** F10, F11. **Confidence:** med.
- **Source:** observed: E-26 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-012 — Production code branches on test flags
- **What:** Python services change behavior on `PYTHON_TEST_MODE`; .NET uses `IsEnvironment("Testing")` although `IsAnyTestEnvironment()` exists.
- **Where:** `scraper_service/services/url_exclusion_service.py:156`, `services/url_pattern_service.py:273,338,393`, `engines/pipeline_state_manager.py:94`, `config/core_pkg/loading.py:20`, `config/loader.py:150`; `Program.cs:91,149,179,216,463,551,573,838,1274,1390`; `Services/Migrations/MigrationSafetyValidator.cs:44`; `Controllers/Admin/TestFixturesController.cs:995`; helper `Infrastructure/HostEnvironmentExtensions.cs:59`.
- **Why it matters:** Tests don't exercise production paths; E2E env gets inconsistent gates (e.g. the minutely poller runs under E2E but not Testing).
- **Blast radius:** F10 and startup of all flows. **Confidence:** high (verified).
- **Source:** observed: C-part (production PYTHON_TEST_MODE), B-23 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-013 — CI/deploy safety net degraded
- **What:** E2E CI jobs red on Docker-build DNS; last two commits undeployed; no post-deploy health check/rollback; privileged reclaim steps `sudo -n … || true` silently skip.
- **Where:** run 34773335801; `.github/workflows/ci.yml:42,240,296,412,509,737,812`; `.github/workflows/deploy-local.yml:39,46`.
- **Why it matters:** No E2E gate on main; broken deploys go unnoticed.
- **Blast radius:** all. **Confidence:** med (CI run state from A, not re-queried; sudo lines verified).
- **Source:** observed: A-02, A-05, A-06 · ledger T-0375 (Blocked) · **Severity:** P2 · **Kind:** safety-net · **Depends:** —

### FIND-014 — No options validation at startup
- **What:** Zero `ValidateOnStart` calls in the codebase.
- **Why it matters:** Misconfigured options fail at first use in production rather than at boot.
- **Blast radius:** all. **Confidence:** high (verified rg = 0).
- **Source:** observed: A-04 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-015 — SSRF: GCP metadata path prefix never matches
- **What:** `_BLOCKED_PATH_PREFIXES` contains `/computeMetadata/` but is compared to a lowercased path.
- **Where:** `scraper_service/utils/url_validator.py:26,94-97`; strict xfail `tests/utils/test_url_validator.py:191-217`.
- **Why it matters:** Defense-in-depth gap only: metadata hosts (`:13-18`) and private/link-local IPs (`:99-117`) are already blocked with default `allow_private=False`, which all callers use (`api/image_download_api.py:251,323`, `api/n8n_webhooks.py:434`). **Downgraded from F's P0 candidate** on this evidence.
- **Blast radius:** F10. **Confidence:** high (verified).
- **Source:** observed: F-11 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-016 — `ex.Message` leaked in 500 responses
- **Where:** `Controllers/Configuration/LlmServerOperationsController.cs:232` (also anonymous body), `LlmServerController.cs:132`, `LlmProviderController.cs:139`, `LlmConfigurationController.cs:89`.
- **Why it matters:** Internal exception text (connection strings, paths) exposed to clients; bypasses `GlobalExceptionMiddleware` sanitization.
- **Blast radius:** F11 (admin-only). **Confidence:** high (verified).
- **Source:** observed: E-13 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-017 — SignalR broadcasts / DB writes from HTTP handlers and hubs
- **Where:** `Controllers/.../FavoritesController.cs:38,47,55,66-75` broadcasts on NotificationHub; `Hubs/NotificationHub.cs:313-386` MarkNotificationAsRead/MarkAll write to DB inside hub; `TestFixturesController.SignalR.cs` (test harness — needs an explicit carve-out, not a violation).
- **Why it matters:** Violates the single source of truth rule (broadcasts only from stream consumers); realtime and persistence can diverge.
- **Blast radius:** F4. **Confidence:** high.
- **Source:** observed: B-06, B-20, B-21 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-018 — Raw `fetch()` bypasses apiService
- **Where:** `frontend/src/lib/services/miscApiService.ts:26,39,61,80,102`; `imageService.ts:80,110,140`; `pushNotifications.ts:99,125`; `authService.ts:177` (duplicate export-data); `routes/.../boat-listings/[id]/+page.ts:29,57`; `routes/sitemap.xml/+server.ts:57`.
- **Why it matters:** Misses CSRF token, refresh/retry, envelope unwrapping; writes may be rejected or insecure.
- **Blast radius:** F2, F3, F1. **Confidence:** high.
- **Source:** observed: B-25 · ns-backlog:ns-e88562413c68ee52 (#26) · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-019 — Scraper run completion never pushed; `scraper:progress` unread
- **What:** Frontend listens for `ReceiveScraperRunComplete` which no backend code sends; run-history drawer polls every 5s; .NET never reads `scraper:progress`.
- **Where:** `Constants/SignalRMethods.cs:38`; `frontend/src/lib/services/signalrService.svelte.ts:497`; `routes/admin/scrapers/[id]/+page.svelte:158,167`; `ScraperRunHistoryDrawer.svelte:29`; `constants/signalr.ts:369`; `Services/Scrapers/ScraperStreamConsumerService.cs:22-26,36`.
- **Why it matters:** Admin scraper pages don't update on completion or progress without refresh.
- **Blast radius:** F10. **Confidence:** high (verified).
- **Source:** observed: H8-04, H-56 · ledger T-0617, T-0618 · ns-backlog:ns-f95ce9ee9ee4a52a (#34, [feature-add] → `requirement-candidate`, traces to the observed 5s polling / missing completion push)
- **Severity:** P2 · **Kind:** flow-completion · **Depends:** —

### FIND-020 — Admin stores drop totalCount (silent truncation)
- **Where:** `frontend/src/lib/stores/scraperStore.svelte.ts:159,333-336`; `adaptiveLearningStore.svelte.ts:429`; `managedLlmStore.svelte.ts:61-82,240,249`.
- **Why it matters:** Lists silently cap at page size; admins cannot see or manage items past it.
- **Blast radius:** F10, F11. **Confidence:** high (J1).
- **Source:** ns-backlog:ns-2cc73c20fd6b8461 (#7), ns-b7c2a06e2407d2e6 (#9), ns-e4699e63ab65c667 (#22), ns-121b5d8038813b6d (#24) · ledger T-0620 · **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-021 — Pagination UI for scrapers list and adaptive-learning profiles
- **Where:** `frontend/src/routes/admin/scrapers/+page.svelte`; adaptive-learning `ScrapersTab.svelte`.
- **Why it matters:** Even with totalCount, no controls exist to reach later pages.
- **Blast radius:** F10, F11. **Confidence:** high.
- **Source:** ns-backlog:ns-56aab61407b6b30e (#32, DEPENDS, [feature-add]), ns-9a1fa72d21837072 (#50, [feature-add]) — `requirement-candidate`, traces to FIND-020 truncation.
- **Severity:** P2 · **Kind:** flow-completion · **Depends:** FIND-020

### FIND-022 — Destructive/sensitive actions lack proper confirmation
- **What:** Account deletion only requires typing the literal `DELETE` (no email or password re-auth); profile page unlinks OAuth immediately with no confirm (ConnectedAccountsPanel does confirm); billing opens a dialog with raw card/CVV inputs for a flow that cannot work (handler only shows an error — raw digits are **not** transmitted, so T-0656's POST claim is outdated).
- **Where:** `routes/app/settings/sections/DeleteAccountModal.svelte:43-61`; `routes/app/profile/+page.svelte:212-217`; `routes/app/billing/+page.svelte:487,286-306`.
- **Why it matters:** Account loss from a hijacked session or misclick; users type card data into a dead form.
- **Blast radius:** F2, F6. **Confidence:** high (verified).
- **Source:** ns-backlog:ns-a194157b589c4ba7 (#13), ns-edf19afee41eda4f (#88), ns-e3a02642f6d33560 (#15) · ledger T-0656, T-0657
- **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-023 — Admin "Edit Plan" wired to a deliberate 501
- **Where:** `Controllers/Admin/AdminSubscriptionsController.cs:150-163` (plans are code-managed in `SubscriptionPlanCatalog`); admin subscriptions UI Edit Plan dialog.
- **Why it matters:** Operators get a dead dialog; UI should be read-only to match the design decision.
- **Blast radius:** F12. **Confidence:** high (verified).
- **Source:** observed: H-01, H-15, H8-01 · ledger T-0638 · **Severity:** P2 · **Kind:** flow-completion · **Depends:** —

### FIND-024 — Placeholder values presented as real data
- **Where:** `Managers/Concrete/Schedule/ScheduleHealthManager.cs:150-151` (CPU/Memory hardcoded 0); `Services/Users/UserPreferenceAggregationService.cs:135-142` (SocialSignalsWeight placeholder); `routes/app/atlas/+page.svelte:1-14` (constellation "coming soon"); `routes/app/market-analysis/tabs/OpportunitiesTab.svelte:113` (dead "Geographic Opportunities"); placeholder-seed branches `SemanticRecommendationsManager.cs:32,48`, `PersonalizedRecommendationManager.cs:1131`; stale placeholder comments `scraper_service/quality/dedup/similarity_methods.py:171`, `adaptive/crawling_strategy_engine/execution.py:143-155`.
- **Why it matters:** Operators and users read fabricated zeros and placeholders as real.
- **Blast radius:** F10, F5, F8, F3. **Confidence:** high (H-04 verified), med others.
- **Source:** observed: H-03, H-04, H-06, H-07, H-09, H-10; residual of ns-f5d13f9a029c9474 (#1) · **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-025 — Missing empty/error states
- **Where:** `routes/app/market-analysis/+page.svelte` (no empty state); `routes/app/location/+page.svelte` (no empty state); `lib/components/admin/clusters/ClusterBrowseGrid.svelte` (no error state); `routes/app/voyage/+page.svelte:103` (full-page error even when stale data exists).
- **Blast radius:** F5, F9, F10. **Confidence:** high.
- **Source:** observed: H-43, H-44, H-45 · ns-backlog:ns-4fb4a0f485ce6353 (#17) · ledger T-0663 · **Severity:** P2 · **Kind:** flow-completion · **Depends:** —

### FIND-026 — Hangfire poller full scan and concurrent job execution
- **Where:** `Jobs/ScheduledJobPollerJob.cs:24-25,46-58` (loads all non-archived jobs with Include every minute; no `DisableConcurrentExecution`, comment admits concurrent runs); `Program.cs:1390-1397` (`Cron.Minutely`); 25 other jobs lack `DisableConcurrentExecution`.
- **Why it matters:** Overlapping poller runs can double-dispatch scrapes; DB load grows with job count.
- **Blast radius:** F10. **Confidence:** high (poller verified).
- **Source:** observed: G-12, G-13 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-027 — Unbounded queries, N+1, tracking on read paths
- **Where:** `PriceHistoryRepository.cs:159-183` (N+1); `GenericRepository.cs:26-60` (GetAllAsync unbounded); `ScraperRunRepository.cs:21-47,109-118`; 21 repositories without AsNoTracking; non-sargable Contains (G-08 :113-114).
- **Blast radius:** F3, F10. **Confidence:** med.
- **Source:** observed: G-03, G-04, G-05, G-06, G-08 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-028 — Sync-over-async, uncancelled work, missing timeouts
- **Where:** `JobDbContextTimeoutFilter.cs:96`; `AdminHealthManager.cs:76-91` (WhenAny losers not cancelled); `GeocodingService.cs:117,134,185,232-247` (no CancellationToken); `ServiceCollectionExtensions.cs:772`, `SecurityServiceCollectionExtensions.cs:37` (AddHttpClient without timeout).
- **Blast radius:** F10, F11. **Confidence:** med.
- **Source:** observed: G-01, G-02, G-07, G-09, G-10 · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-029 — Test theater on named effects / mocked SUT
- **What:** Only these qualify under rule 4: `Tests/Unit/.../MemoryCacheServiceTests.cs:481` `FlushDatabaseAsync_ShouldRemoveAllEntries` (no assert); `scraper_service/tests/.../test_rate_limiter.py:355` `test_release_increments_semaphore`; `test_session_manager.py:196`; `test_price_parsing.py:588` (assert-not-None); mock-the-SUT `test_session_manager.py:47,55`, `test_crawl4ai_engine.py:465`, `test_config_polling.py:336`; orphaned `Tests/Frontend/component.test.js` (541 lines).
- **Blast radius:** F10, F11, F3. **Confidence:** high (C), C-part items marked unverified by their author.
- **Source:** observed: C 2a (MemoryCache:481), C 2f, C 2g, C-part (named no-assert/not-None) · **Severity:** P2 · **Kind:** safety-net · **Depends:** —

### FIND-030 — Core-flow E2E scenarios quarantined
- **Where:** `Tests/E2E/Features/MarketMap/MarketMap.feature:1-4`, `ClusterDiscovery.feature:1-4` (@ignore); `MFA.feature:155-209` (7 @flaky); `ScraperManagement.feature:26-40`; `Favorites.feature:74-75,236`; `BoatDetails.feature:190-191`; `AtlasContent.feature:18-19`; T-0688 Wave-0 features (C 2e list).
- **Blast radius:** F2, F4, F5, F8, F10. **Confidence:** high.
- **Source:** observed: C 2e, H8-12, H8-13 · ns-backlog:ns-c70a186c2f4ff355 (#78), ns-50c4443e029b34a0 (#79), ns-85d5e2f49234bd9a (#83), ns-4378255568cade47 (#84), ns-4aa3c8d396a1e300 (#85), ns-49f7c51bc840ce90 (#86), ns-e2803d66382e2f5a (#87)
- **Severity:** P2 · **Kind:** safety-net · **Depends:** FIND-013 (E2E CI must run)

### FIND-031 — E2E seed/stub gaps keep scenarios off
- **Where:** `AdaptiveLearning.feature:1-5` (no `E2EAdaptiveLearningSeeder`, no test ids); `T-0688-god-class-split-config-llm.feature:139-143` (no health-history UI); `T-0688-...-recommendation-manager.feature:46-50,177-182`, `Recommendations.feature:1` (no semantic stub).
- **Source:** ns-backlog:ns-d29672f4e3f965ef (#80), ns-3861c734cde9cd92 (#81), ns-5021bc110c8e483b (#82) — all [feature-add] → `requirement-candidate`, each traces to an observed @ignore/@flaky scenario (C 2e).
- **Blast radius:** F11, F5. **Confidence:** high. **Severity:** P2 · **Kind:** safety-net · **Depends:** FIND-030

### FIND-032 — Critical classes untested
- **What:** Untested: Controllers 119/151, Managers 140/215, Services 323/442, Jobs 38/51. Largest: AdminDatabaseResetManager 799 LOC, ManagedLlmReconcilerHostedService 819, BoatListingSearchManager 783, BoatsController 735, SubscriptionCheckoutService 649, MfaController 628; frontend `signalrService.svelte.ts` (3,078 LOC) + 9 stores; `scraper_service/main.py` never imported by tests; `cancellation/poller.py` untested; COVERAGE_GAPS.md 472/573 modules.
- **Blast radius:** F2, F3, F6, F10. **Confidence:** med (name-matching heuristic).
- **Source:** observed: C coverage, C-part coverage · ns-backlog:ns-0bd66964f4343bde (#2) · **Severity:** P2 · **Kind:** safety-net · **Depends:** —

### FIND-033 — Security regression tests absent
- **What:** No NetArchTest project or layering rule; no hub broadcast-authorization rule; no Admin-controller `[Authorize]` rule; no SegmentFilterResolver ownership tests; no guard against raw card field transmission; no AuthOAuthController tests.
- **Where:** `Tests/SailNexus.Tests.Unit.csproj`; `Managers/Concrete/Analytics/SegmentFilterResolver.cs`; `Controllers/Users/AuthOAuthController.cs:119,291,383,410`.
- **Source:** ns-backlog:ns-764db3b70c65ac16 (#6), ns-3d3adcdfa7269db6 (#21, DEPENDS — spec must accept inline `IsInRole` checks, not only attributes), ns-ef9b2bb014f1a40b (#23), ns-e171f0c7979e7add (#33), ns-234ceb0193aa14c0 (#36), ns-4df35ff879598a17 (#89)
- **Blast radius:** F2, F4, F6, F12. **Confidence:** high. **Severity:** P2 · **Kind:** safety-net · **Depends:** FIND-001, FIND-002 (for #21/#23 to pass)

### FIND-034 — API/type contract regression tests absent
- **What:** No `ApiEnvelopeContractTests` (bare `List<T>` or single-item); no DTO/enum type-generation drift gate (`scripts/generate-enum-types.js`, `scripts/generate-frontend-types.sh`); no FileSizeCap tests; no complete SortKey test; no formatPrice-currency guard.
- **Source:** ns-backlog:ns-a66d155c6c018129 (#19), ns-2b950dc0104ae49e (#47), ns-0dbdf22dd4f7c4d3 (#5, LIVE-DRIFTED path), ns-898f6c2ca8c10867 (#8), ns-e3618c61860c7a81 (#25, DEPENDS), ns-13916b533501e3c5 (#30, DEPENDS)
- **Blast radius:** all. **Confidence:** high. **Severity:** P2 · **Kind:** safety-net · **Depends:** FIND-007, FIND-006 (#25), FIND-005 (#30)

### FIND-035 — Alert matchers and alert UI components untested
- **Where:** `Services/Alerts/Matchers/BoatWatchMatchStrategy.cs`, `SavedSearchWatchMatchStrategy.cs`, `MarketWatchMatchStrategy.cs:37-49`, `DealWatchMatchStrategy.cs:24-36`, `DreamBoatWatchMatchStrategy.cs:26-36`; `Services/Alerts/PreferenceResolver.cs`; `lib/components/alerts/WatchedBoatCard.svelte:121,127`, `InlineAlertConfig.svelte`, `InlineAlertEditor.svelte:59-88`.
- **Source:** ns-backlog:ns-663b5a0ed6993542 (#41), ns-b909b15e357731f9 (#43), ns-94a28db4350ddc21 (#44), ns-0c6d56ea82a74082 (#52), ns-7104965eafc67b1a (#53), ns-10a86c08cca5935b (#54), ns-54794ea0f14be8cd (#55), ns-3c3fcbd618733c94 (#56), ns-8ead668e3c8a5f9a (#75)
- **Blast radius:** F4. **Confidence:** high. **Severity:** P2 · **Kind:** safety-net · **Depends:** —

### FIND-036 — Dedup scoring diverged between .NET and Python
- **Where:** `Services/.../DeduplicationService.cs:9-53` vs `scraper_service/.../duplicate_detector.py:150-186`, `similarity_methods.py`.
- **Why it matters:** Duplicate decisions differ by which side evaluates; duplicate listings or false merges.
- **Blast radius:** F3, F10. **Confidence:** med.
- **Source:** observed: D-02 · **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-037 — Default scraper-configuration seed never runs
- **What:** `InitializeApplicationServicesAsync` (only caller of `InitializeDefaultConfigurationsAsync`) has no caller; `ScraperDataSeeder` seeds configs but only from `AdminDatabaseResetManager`.
- **Where:** `Extensions/ServiceCollectionExtensions.cs:1336-1341`; `Data/ScraperDataSeeder.cs:90`; `Managers/Concrete/Admin/AdminDatabaseResetManager.cs:29,48`; `Managers/Concrete/ScraperConfigurationManager.cs:100` (436-line seed body).
- **Why it matters:** Fresh environments start with no default Boats.com configuration unless an admin resets the database.
- **Blast radius:** F10. **Confidence:** med — no-caller verified; other startup seeders (DbSeeder) not traced.
- **Source:** observed: H-50, H-60, I-08 · **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-038 — Public pages have no footer
- **Where:** `frontend/src/routes/+layout.svelte:278` (AppFooter only under `/app`; no public branch).
- **Why it matters:** /terms and /privacy unreachable from /, /login, /register, /pricing — legal exposure.
- **Source:** ns-backlog:ns-b7235523c154fcdf (#38, [feature-add] → `requirement-candidate`, traces to the observed missing public branch) · ledger T-0669
- **Blast radius:** F1. **Confidence:** high. **Severity:** P2 · **Kind:** flow-completion · **Depends:** —

### FIND-039 — `searchBoats` has no AbortSignal
- **Where:** `frontend/src/lib/services/apiService.ts:2505`; `routes/app/specifications/+page.svelte`, `routes/app/boats/+page.svelte`.
- **Why it matters:** Out-of-order responses overwrite newer results.
- **Source:** ns-backlog:ns-f7ebc0a23cd885e5 (#42) · **Blast radius:** F3. **Confidence:** high. **Severity:** P2 · **Kind:** correctness · **Depends:** —

### FIND-040 — Whole `/api/auth` prefix CSRF-exempt
- **Where:** `Program.cs:1258`.
- **Why it matters:** Any future cookie-authenticated state change under `/api/auth` is exempt by default; the exemption should list only the pre-auth routes. No current exploit (F verified).
- **Source:** observed: F-10 · **Blast radius:** F2. **Confidence:** med. **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-071 — OAuth callback stores access and refresh tokens in localStorage
- **Where:** `frontend/src/routes/auth/oauth/callback/+page.svelte:83-84`.
- **Why it matters:** Any script injection harvests a long-lived refresh token for every OAuth user. The Atlas `{@html}` XSS (T-0667) is fixed, so this is defence in depth, not an open exploit.
- **Blast radius:** F2 · **Confidence:** high (verified) · **Source:** ledger T-0668 (K: LIVE, suggested P1) · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-072 — Raw email addresses in Information-level logs
- **Where:** `Controllers/Users/UserController.cs:467`; `Controllers/Users/UserMfaController.cs:101,131,158`; `Managers/Concrete/UserManager.cs:86,103` (every login attempt); `Managers/Concrete/Admin/AdminDatabaseResetManager.cs:708,711`. `Infrastructure/Logging/LogRedaction.MaskEmail` exists and is used elsewhere.
- **Why it matters:** Clear-text PII retained in production logs on the core login path (data-minimisation).
- **Blast radius:** F2, F12 · **Confidence:** high (K grep) · **Source:** ledger T-0676 (K: LIVE-DRIFTED) · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-073 — Image uploads validated by extension and size only
- **Where:** `Services/Users/UserListingSubmissionService.cs:282-318`; `Services/Users/UserBoatModelSubmissionService.cs:438-463` (extension allow-list + 10 MB; no ContentType or magic-byte check); files stored under `wwwroot/uploads/…`.
- **Why it matters:** Authenticated submitters can store arbitrary bytes behind an image extension served from the app origin. Also rejects silently (`continue`) — the user isn't told which image was dropped.
- **Blast radius:** F7 · **Confidence:** high (K) · **Source:** ledger T-0679 (K: LIVE-DRIFTED) · **Severity:** P2 · **Kind:** hardening · **Depends:** —

### FIND-074 — Committed Testing JWT key and security-off config with no boot guard
- **Where:** `appsettings.Testing.json` (static `Jwt:Key`, rate limiting/HTTPS/CSRF disabled, AutoBlock threshold 1,000,000); `Program.cs` has no guard refusing `Testing` outside CI/in-process tests. Only `.github/workflows/ci.yml` sets `Testing`; compose files use Development/Production/E2E.
- **Why it matters:** One environment variable turns every security gate off and signs tokens with a public key. No live exposure found.
- **Blast radius:** all · **Confidence:** high (K) · **Source:** ledger T-0680 (K: LIVE) · **Severity:** P2 · **Kind:** hardening · **Depends:** —

## P3

### FIND-041 — Dead DI registrations and never-hosted services
- **What:** 57 DI orphans (exact registration lines in H-part-di-orphans): documentation stack `ServiceCollectionExtensions.cs:456-469,133,114`; data-quality `:581-586` (QualityReportService placeholder `Services/DataQuality/QualityReportService.cs:48-95`; QualityMonitoringService registered scoped `:586`, never hosted, so its loop try/catch bug `QualityMonitoringService.cs:73-88` is unreachable); LLM template `:716-723,76` (LlmTemplateBatchService `:45,163` undisposed SemaphoreSlim); boat-specs `:742-753`; ScraperCallbackProcessor `:1118`; DataQualityController fully dead.
- **Confidence:** med — "re-verify callers before deleting".
- **Source:** observed: H-05, H-46, H-51, H-52, H-53, H-63, E-17, G-11, H-part-di-orphans
- **Blast radius:** F10, F11 · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-042 — Unit-test tickets targeting the dead DataQuality stack
- **What:** Tests requested for QualityThresholdService, DataQualityService.ValidateListingAsync, QualityMonitoringService (:44,91,122,153,189,221,294), QualityReportService, QualityTrendService. All LIVE, but the classes are orphaned (FIND-041); deleting them supersedes the tests (house rule: delete dead code).
- **Source:** ns-backlog:ns-96a2a3f1c09db5d4 (#37), ns-646781c479b512ad (#39), ns-46fb752cd4666cf3 (#49), ns-a21c9bd0b5fcf8e9 (#51), ns-75bd46ed3f27a434 (#71), ns-498c241d22f23b46 (#73)
- **Blast radius:** F10 · **Confidence:** high · **Severity:** P3 · **Kind:** safety-net · **Depends:** FIND-041

### FIND-043 — Caller-less controllers/routes and parallel twins
- **What:** ScraperPythonController (after FIND-001); scheduling surface (43 no-caller routes across ScheduleAnalytics/Bulk/Conflicts/Cron/Jobs/Maintenance); SILearningController 13 unreached actions; BoatsController image CRUD (7) and by-make/PUT/DELETE; ClusterPublicController follow/unfollow/subscriptions-mine; `/api/listings/*` AI/search twins of `/api/boats/*` (parallel implementation); ImagesController routes referenced only by unbound `T-0688-god-class-split-image-trio.feature`; ScraperAlertsController test-only; per H-part-routes: BoatListingInquiries calculate-financing/stats/watch-pdf, MarketController POST analysis, AntiBotConfiguration 5 routes, LlmRequestLog 6, ProxyProvider 3 + metrics (Python stopped calling), admin DB seed with no UI, Health detailed/service/history.
- **Confidence:** med — H §3 batch classification rules differed; **re-verify callers before deleting**.
- **Source:** observed: H-64, H-65, H-66, H-67, H-68, H-69, H-70, H-71, H-part-routes-a844/batches/F/rest
- **Blast radius:** F10, F11, F3 · **Severity:** P3 · **Kind:** cleanup · **Depends:** FIND-001

### FIND-044 — Frontend methods calling non-existent backend routes
- **Where:** `frontend/src/lib/stores/scraperTemplateStore.svelte.ts:469-471,484-486` (`/admin/scraper-templates/{id}/preview`, `generate-config` — no backend route, no callers of either method: verified); `apiService.ts:3696-3720` six schedule routes that don't exist; frontend `/api/boats/specifications/bulk-scrape` (non-existent).
- **Source:** observed: B-27, H-30, H-31, H-32, H-62, H-part-routes (bulk-scrape)
- **Blast radius:** F10 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-045 — Dead Python modules, constants, and stubs
- **What:** 25 of 29 `CallbackEndpoints` constants unreferenced outside tests (verified; only ADAPTIVE_LEARNING, ACKNOWLEDGE_CANCEL, FIXTURE_SEED_COMPLETED, PIPELINE_RUN_STATUS used — resolves B-17 vs H-part-routes-F: only UpdatePipelineRunStatus is confirmed called via constant); `scraper_service/browser/interaction/` ~1,220 dead lines; `stealth.py`, `user_agents.py` unused; `api/n8n_webhooks.py:56-116` no-op stub mounted at `main.py:25,1262`; SignalR constants `DealQualityError` (`SignalRMethods.cs:273`), `ServerSnapshot` (:376); ~18 broadcasts with no listener (`LogIntegrityVerificationJob.cs:186,294,321`, `SemanticAnalysisTriggerJob.cs:252`, `ScraperAdminManager.cs:224,345`, …).
- **Source:** observed: B-17, H-08, H-17, H-54, H-55, H-58, H-59
- **Blast radius:** F10 · **Confidence:** high/med · **Severity:** P3 · **Kind:** cleanup · **Depends:** FIND-004 (keep ACKNOWLEDGE_CANCEL until fixed)

### FIND-046 — Dead DbSets
- **Where:** `Data/SailboatNexusContext.cs:242` ClusterMaintenanceRuns, `:257` ExperimentVariants.
- **Confidence:** med — **only 14 of 195 DbSets sampled** (H §7); full sweep pending.
- **Source:** observed: H-18, H-19, H-20 · **Blast radius:** — · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-047 — Retired feature-flag remnants
- **Where:** `frontend/src/lib/featureFlags/keys.ts:4-10`; `FeatureFlagCard.svelte:151`; stale flag-gate comments `Program.cs:1672,1679,1705,1714,1724`, `ServiceCollectionExtensions.cs:297-299,820-821`, `ListingRepository.Search.cs:156`. The flag system itself is empty and inert (keep).
- **Source:** observed: H-12, H-13, H-14, H-47, H-48, I-107 · **Blast radius:** F11 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-048 — Byparr migration left FlareSolverr identifiers everywhere
- **What (conflict resolved, counted):** 1,494 case-insensitive `flaresolverr` occurrences excluding node_modules/.elevation — scraper_service 793 (299 in tests), Migrations 236 (historical, must not be edited), docs 86, frontend 62, Services 53, Controllers 37, Models 25, Tests 21, scripts 8, .github 2; `byparr` 49. Compose is intentionally consistent: service key and `container_name: flaresolverr` with `image: ghcr.io/thephaseless/byparr:latest` (`docker-compose.yml:60-62`, `scraper_service/docker-compose.yml:10-12`, `docker-compose.test.yml:66`) — A/H-29 correct for compose. Live code identifiers remain: `FlareSolverrClient`/`flaresolverr_client.py`, `FLARESOLVERR_URL`, `HttpClientKind.Flaresolverr`, `pyproject.toml:30` marker, .NET config properties `FlareSolverrUrl/UrlExternal/Enabled/*TimeoutMs` (33-39 each). J1's "~150" undercounts ~10×.
- **Source:** ns-backlog:ns-f9e6a1d4de4d3f0a (#3); observed: H-29
- **Blast radius:** F10 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-049 — Layering violations
- **Where:** 35 controllers inject DbContext (`AuthController:47`, `AnalyticsController:33-34`, `SemanticIntelligenceLearningController:207`, `TestFixturesController`); 5 controllers inject repositories (`ImagesController:27`, `UrlClassificationController:19`, `RecommendationController:44-45`, `PromotedFixturesController:25`, `SILearningController:739,812,848,902`); repositories inject IUserService (`DashboardRepository:29-31`, `UserRepository:15`, `SavedSearchRepository:15`, `UserPreferencesRepository:12`); `ListingRepository:24-25` domain-event publisher; Data→Managers imports (`BoatSeeder.cs:6-16`, `BoatFeatureListMigrator:3`, `ScraperDataSeeder:6`, `BoatListingMap:6`); hubs call managers (`RecommendationHub:398,418,630`, `SemanticIntelligenceHub:18-23`); manager→manager (`JourneySnapshotManager:31,36`, `LlmServerBroadcaster:14,19`); service locator (`SidebarSystemStatusService:124,153`, `AlertTriggerService:102`, `ClusterDevBootstrapHostedService:109`, `SystemSettingsLiveStoreInitializer:34`, `SystemJobExecutorService:122-264`); Python api imports (`adaptive/integration_manager.py:186`, `integrations/config_polling.py:314`); `IPythonScraperHttpClient.cs:1-17` is only a factory; 13 managers bypass repositories.
- **Source:** observed: B-01, B-02, B-03, B-04, B-05, B-07, B-08, B-09, B-12, B-13, B-19, B-22, I-94, I-95, I-108
- **Blast radius:** all · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** FIND-033 (#6 arch tests lock the fix)

### FIND-050 — God classes and oversized files
- **Where:** `PersonalizedRecommendationManager` 19 deps; `RecommendationController`, `PythonBootstrapController` 16 deps; `Program.cs` 2,189 lines (cap 120); `ServiceCollectionExtensions.cs` 1,342 (cap 200); `SILearningController` 1,272 LOC / 29 actions; `apiService.ts` 5,563 LOC; `extract_fixtures.py` 2,833; `BoatCard.svelte` 973; favorites page 1,134; store monoliths (I-41..I-51, I-62, I-63); 83 oversized Python files, 80 Svelte, 20 stores.
- **Source:** observed: B-10, B-11, I-41..I-63 (I-52, I-53, I-54, I-55, I-56, I-57, I-58, I-59, I-60, I-61), I-120 · ledger T-0688 (unverified)
- **Blast radius:** all · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-051 — Long functions
- **Where:** `ScraperDataSeeder.cs:208` (436 lines); `SearchFilterService.cs:41` (205); `scraper_service/.../fetch.py:13` (526); `main.py:692` lifespan (521); I-09..I-40 list. Atlas seed content exempt (I-01..I-06).
- **Source:** observed: I-07, I-09..I-40 · **Blast radius:** F10, F3 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-052 — Wide signatures and boolean flag parameters
- **Where:** `StructuredLoggingService` (I-64..I-71); `llm_request_logger.py:311` (38 params); `crawl4ai_config_factory.py:67`; 68 boolean parameters; `PaymentService.GetStripeApiKey(isDevelopment)` (security-adjacent — key selection by caller flag).
- **Source:** observed: I-64..I-85 · **Blast radius:** F6, F11 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-053 — Duplicated logic
- **Where:** LLM provider parsing ×3; formatPrice helpers ×2 (see FIND-005); currency-symbol switch ×5 (`FavoriteCollector.cs:151` …); ClusterMemberPayload mapping (`ClusterAdminService:328-341` vs `ClusterMutationService:483-495,659-673`); three LLM clients; JsonSerializerOptions built at 51 sites; journey collectors ×7; Atlas manager ctors; seed packs; `ScraperConfigurationManager` 5 blocks, `AdminDatabaseClearManager`; `BoatListingDetailsManager:210-227` vs `MappingHelpers:132-149,272-289`; DTO shapes; PythonSemanticHealthManager/SemanticDtoMappers; orchestrator init; validators end_to_end; embedding_preprocessor caching; four CircuitBreaker classes (`utils/resilience.py`, `queued_server_worker/state.py`, `aspnet_client_pkg/base.py`, `anti_bot/circuit_breaker.py`).
- **Source:** observed: D-01, D-03..D-09, D-11..D-19, B-14 · **Blast radius:** F3, F5, F10, F11 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-054 — Primitive obsession and implicit coupling
- **What:** Price without Currency (41 properties); units as decimals; ad hoc Redis key strings; raw int/string IDs; 383 int duration fields; URLs as strings; AlertType rename workaround; manually mirrored stream constants .NET↔Python and hardcoded consumer constants; mixed abstraction levels (I-86..I-93); feature envy (I-96..I-98); `*Service`-named BackgroundServices; `main.py` lifespan temporal coupling; `transport_lifecycle.py:43` ensure-ready.
- **Source:** observed: I-86..I-93, I-96..I-106, I-109, I-112..I-115, I-117, I-118 · **Blast radius:** F3, F10 · **Confidence:** med · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-055 — Fallback defaults masking misconfiguration
- **Where:** `Infrastructure/SecurityAuditService.cs:100-104` (password-policy audit defaults false); `Jobs/BoatImageAnalysisJob.cs:196` (`http://localhost:5000` fallback); `ConfigurationAuditService.cs:263`.
- **Source:** observed: E-24, E-25, E ConfigurationAuditService note · **Blast radius:** F10, F12 · **Confidence:** med · **Severity:** P3 · **Kind:** hardening · **Depends:** FIND-014

### FIND-056 — Python `raise` without `from`
- **Where:** `url_validator.py:75,115`; `error_handling.py:391,406,483,506`; `main.py:736,769`; `atlas_routes.py:283`; `promotion_routes.py:201`; `session_scrapers.py:810`; `loader.py:435`; `crawl4ai_pkg/engine.py:545`.
- **Source:** observed: E-05, E-06, E-07, E-08, E-09 · **Blast radius:** F10 · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-057 — Weak tests
- **What:** 203 Verify-only Moq tests (FeedbackLearningJobTests 14, DealQualityMonitorJobTests 11, RecommendationBroadcastJobTests 10, StaleRunCleanup 9, SemanticAnalysisTrigger 8, AdaptiveLearningOptimizerTests:172,192 …); 12 no-throw .NET tests (ScraperHealthMonitorServiceTests:130,308; MemoryCache:203; RateLimiting:380; JwtToken:630; EnrichmentResultsConsumerTests:52,80; PythonScraperCallbackServiceTests:91,188,221; MatchReasonBuilderTests:180; LlmActivityStateTests:148) — legitimate but weak, not theater; C-part 50 no-assert / 10 not-None / 6 test try/except (unverified per C-part caveats); real sleeps `anti_bot/test_circuit_breaker.py:98,107,116`; PYTHON_TEST_MODE set/unset unbalanced across ~15 test files.
- **Source:** observed: C 2a (rest), C 2b, C real sleeps, C PYTHON_TEST_MODE, C-part · **Blast radius:** F10, F11 · **Confidence:** med · **Severity:** P3 · **Kind:** safety-net · **Depends:** —

### FIND-058 — Test infrastructure waste and drift
- **What:** Vitest runs twice (`Tests/Unit/Frontend/FrontendVitestTests.cs:200-214` + standalone gate; CI "Run Unit Tests"); `ci.yml` unit filter lacks Database exclusion but no Database trait exists (no-op); `EmailServiceTests.cs:43-46` constructs a real SendGridClient (`EmailService.cs:71`); 173 unused E2E step definitions (~90 in SubscriptionSteps.cs), 6 unused page objects.
- **Source:** observed: A-01, A-03, C §6, C-02, C E2E inventory · ns-backlog:ns-e33af64a4c13470b (#77) · **Blast radius:** — · **Confidence:** high · **Severity:** P3 · **Kind:** safety-net · **Depends:** —

### FIND-059 — Market-intelligence managers/tabs untested
- **Where:** `Engines/Concrete/DealAnalysisEngine.cs:541,561`; CompetitiveAnalysisManager, MarketDemandManager (0 tests); `MarketTrendAnalysisManager` price predictions; `MarketSegmentsManager`; market-analysis `InsightsTab.svelte:59-61`, `SegmentsTab.svelte:18,44,76`, `TrendsTab.svelte:28,89-95`, `OpportunitiesTab.svelte:17,24`, `+page.svelte:447-458`; `marketMapStore.svelte.ts:97,101,166`.
- **Source:** ns-backlog:ns-a7786ff970f8094f (#27), ns-7d52489d4995ec3d (#29, LIVE-DRIFTED), ns-8b06239050ebc2ba (#31), ns-6db9172379deb42d (#35), ns-5c71d3b015ac5bb8 (#58), ns-64b347c8b9f74d4d (#60), ns-f93d164eed23a546 (#61), ns-3ae97b16fc07b44b (#62), ns-1d26fec7701b2102 (#63), ns-396aa5466144378f (#72)
- **Blast radius:** F5 · **Confidence:** high · **Severity:** P3 · **Kind:** safety-net · **Depends:** —

### FIND-060 — Frontend stores/utilities untested
- **Where:** `boatStore.svelte.ts:26,207,240-274`; `confirmDialog.svelte.ts:60-76`; `favoritesStore.svelte.ts:67-90`; `featureFlagStore.svelte.ts:23,34,56`; `dashboardStore.svelte.ts:44,176`; `section-observer.svelte.ts:30-32,78,118,138,148`, `config-navigation.svelte`; `clusterAdminStore.svelte.ts:92,399`.
- **Source:** ns-backlog:ns-5981460c1b20262d (#64), ns-e0ad3750bb31bf18 (#65), ns-5846ec48bfa4e2f8 (#66), ns-b35411aade683bb5 (#67), ns-4e9f0b1bc01d7c6b (#68), ns-03777f38d59ec38c (#69), ns-88125d20753cc03d (#70, soft-depends #69), ns-2c01e31e379433de (#74)
- **Blast radius:** F3, F4, F11 · **Confidence:** high · **Severity:** P3 · **Kind:** safety-net · **Depends:** —

### FIND-061 — Python unit tests missing
- **Where:** `adaptive/learning_orchestrator_pkg/scheduling.py`; `quality/dedup/string_similarity.py:17-63`; `quality/scoring/dimension_scorers.py:841-882`; `utils/safe_json.py:31,34,56,114`; `adaptive/learning_orchestrator_pkg/task_processing.py:20,21,281`.
- **Source:** ns-backlog:ns-af85d5e2a6ba2991 (#45), ns-5ecd7d88bb70b91e (#46), ns-54df2a6f3d238b1e (#57), ns-5855b95fd8aab228 (#59), ns-0b1df558fe30ffd5 (#76)
- **Blast radius:** F10 · **Confidence:** high · **Severity:** P3 · **Kind:** safety-net · **Depends:** —

### FIND-062 — App routes unreachable from navigation; pending admin menu
- **Where:** not linked from nav: `routes/app/deals`, `location`, `market-analysis`, `market-intelligence`, `recommendations`, `submit-listing`, `submit-model`, `my-submissions`, `specifications`, `profile` (med); `lib/components/admin/sidebar/adminMenuConfig.ts:75-81` + `AdminSidebar.svelte:264` pending items.
- **Source:** observed: H-02, H-33..H-42 · **Blast radius:** F3, F5, F7 · **Confidence:** high (profile med) · **Severity:** P3 · **Kind:** flow-completion · **Depends:** —

### FIND-063 — Build/type warnings
- **What:** 131 compiler warnings (nullable, CS1998 async without await, EF1002 raw SQL interpolation ×4, NU1503), 1 svelte-check a11y warning (`ClusterDetailHeader.svelte:203`).
- **Source:** observed: A gate baseline · **Blast radius:** — · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-064 — robots.txt missing; sitemap incomplete
- **Where:** `frontend/static/` (no robots.txt); `frontend/src/routes/sitemap.xml/+server.ts:29-37` (missing /help, /support; /browse is a redirect).
- **Source:** ns-backlog:ns-e91fdc156a9e2302 (#40), ns-4afa423b9ecafd45 (#48) — [feature-add] → `requirement-candidate`, traces to observed missing file/routes · ledger T-0670 (sitemap part outdated: sitemap now exists)
- **Blast radius:** F1 · **Confidence:** high · **Severity:** P3 · **Kind:** new-value · **Depends:** —

### FIND-065 — Alert CRUD SignalR broadcast contract
- **What:** No AlertCreated/Updated/Deleted events exist (only journey `PriceAlertCreated`/`SmartAlertCreated`).
- **Source:** ns-backlog:ns-0859cb0243d83b60 (#20) — [feature-add] `requirement-candidate` **→ DEFERRED candidate**: the user-visible gap (stale alerts across tabs, T-0662) is unverified at HEAD.
- **Blast radius:** F4 · **Confidence:** high (absence) · **Severity:** P3 · **Kind:** new-value · **Depends:** FIND-017

### FIND-066 — Admin-granted Pro: fake Stripe ids and no audit entry
- **What:** Admin plan grants write `StripeSubscriptionId = "admin_{userId}_{guid}"` / `StripeCustomerId = "admin_{userId}"` and record only a plain log line, no admin audit-log entry. Webhook collision is closed: every webhook path in `SubscriptionCheckoutService` skips non-Stripe rows (`:317,392,467,553,607`) and `SubscriptionLapseReconcileJob.cs:58` filters to Stripe — so K's P1 claim that webhooks don't skip admin grants is refuted (K grepped only `StripeWebhookHandler.cs`). Admin grants never lapse by design (lapse job ignores them) — acceptable only if the admin UI says so.
- **Where:** `Controllers/Admin/AdminSubscriptionsController.cs:238-297`; `Models/Subscription/UserSubscription.cs:27-30,194`.
- **Why it matters:** Fake ids pollute Stripe-id columns and reporting; no audit trail for who granted paid plans.
- **Blast radius:** F6, F12 · **Confidence:** high (orchestrator verified the skip sites) · **Source:** observed: H8-19 · ledger T-0634 (K) · **Severity:** P3 · **Kind:** correctness · **Depends:** —

### FIND-067 — Documentation drift
- **Where:** `docs/PYTHON_SCRAPER_ARCHITECTURE.md:56` (non-existent listings kinds specification/extraction_review; callback_publisher path); docs claim lifecycle controller does register/boot (only cancel routes exist) — also CLAUDE.md "Worker lifecycle" paragraph; `docs/FEATURE_MAP.md:182` stale, hosted-service list drift, says Python writes enrichment DLQ; `docs/TESTING.md` describes a non-existent Architecture suite.
- **Source:** observed: B-15, B-18, B doc-drift note, H-11, H-16, H-49, C-01 · ns-backlog: (C-01 overlaps ns #6 deliverable) · **Blast radius:** — · **Confidence:** high · **Severity:** P3 · **Kind:** cleanup · **Depends:** —

### FIND-075 — Latent authorization footguns
- **Where:** `Controllers/Boats/DealScoreController.cs:14-16` class-level `[AllowAnonymous]` (one GET today); `Controllers/Users/UserBoatModelSubmissionsController.cs:65-66` `AnalyzeBoatMatch` relies on the class default; `Program.cs:179-211` Development/Testing CORS allows any 10./172./192.168. origin with credentials; `Repositories/Concrete/GenericRepository.cs:286-289` `FromSqlAsync` → `FromSqlRaw` with zero callers (delete).
- **Why it matters:** Each is one edit away from an exposure; none is exploitable at HEAD.
- **Blast radius:** F3, F7 · **Confidence:** high (K) · **Source:** ledger T-0681, T-0684, T-0683, T-0682 (K) · **Severity:** P3 · **Kind:** hardening · **Depends:** FIND-033 (arch/auth rules lock these)

### FIND-076 — Adaptive Learning Events tab renders `[object Object]`
- **Where:** `frontend/src/routes/admin/adaptive-learning/sections/EventsTab.svelte:102-104`.
- **Blast radius:** F11 · **Confidence:** high (K) · **Source:** ledger T-0629 (K: LIVE) · **Severity:** P3 · **Kind:** correctness · **Depends:** —

## Cosmetic

### FIND-068 — Root clutter, untracked files, root build shim
- **Where:** repo root `AUDIT_V2*`, `AUDIT_V3.md`, `AUDIT_FINDINGS*`, `MASTER_REFACTOR_PLAN*`, `OVERNIGHT_REFACTOR_PLAN*`; untracked files (H-27, H-28); root `package.json` build shim.
- **Source:** observed: H-22, H-23, H-24, H-25, H-26, H-27, H-28, A-07 · **Blast radius:** — · **Confidence:** high · **Severity:** cosmetic · **Kind:** cleanup · **Depends:** — (AUDIT_V3 residuals already carried into FIND-006/FIND-024)

## Dropped

| id | reason |
|---|---|
| ns-f5d13f9a029c9474 (#1) | DONE (mostly): commits e8e10918, 2aae67f9, d87b5b95, 911c1c9e, d5a60d08, 46ac6231, 496ad485, e62c16af, 8c9a6198, ada8af07, 69bdbb92, c33e3f86, 92ab6f33, 9f9076b2 closed the HIGH/MEDIUM AUDIT_V3 items; residuals moved to FIND-006 and FIND-024 |
| ns-0042837d7d0c6b8a (#4) | STALE: `git ls-files` for all 5 paths empty; covered by `.gitignore:9,11,600,695` |
| H8-02 / T-0666 | STALE: `Controllers/Users/AuthController.cs:563-609` ResetPassword accepts Email or userId |
| H8-07 … H8-11 | AUDIT_V3 items (enrich-data 404, sail-area DTO, TimeOnPlatform, profile OAuth "Coming Soon", settings toggle wiring) closed per J1 #1 commit list; not re-verified per line |
| H8-14 | Disproven: `Infrastructure/CsrfProtectionMiddleware.cs:111-132` validates all state-changing methods |
| H8-15 | Disproven: `Controllers/Boats/BoatAIAnalysisController.cs:57-223` Pro+ gates present |
| H8-16 | Disproven: `Models/Auth/RefreshTokenRecord.cs:1-18` hashed tokens + family reuse detection |
| H8-17 | Disproven: `Controllers/Users/SubscriptionController.cs:571-585` ProcessedStripeEvents idempotency |
| H8-18 | Disproven: `AlertEventReceived` sent at `InboxChannelAdapter.cs:70`, `TransactionalEmailService.cs:243`, frontend listens |
| E-20 | False positive: `scraper_service/main.py:736-744` raises `SystemExit(1)` on config failure outside test mode (verified) |
| E-14 | Report's own verdict: mostly appropriate validation-typed catches |
| E-16 | Clean: GlobalExceptionMiddleware well-built |
| E-18 | Clean: EnrichmentResultsConsumer per-message DLQ handling sound |
| E-19 | Clean: NotificationDispatcherBackgroundService retries with backoff |
| F-04, F-09 | Informational (docker.sock surfaces are admin-gated; SubscribeToClusterAdmin intentionally ungated per documented decision) |
| B-24 | Clean: 0 "unified" violations |
| B-28 | Cosmetic noise: case-only route match, not a bug |
| B-29 | Compliant |
| D-10 | Not a problem: partial-class split files |
| D-20 | Vendored shadcn generated UI components (calendar/range-calendar pairs) |
| D-21 | Cosmetic noise: controller header boilerplate |
| H-21 | Clean |
| I-01 … I-06 | Exempt: Atlas seed-content long functions (I's exemption rule) |
| I-110, I-121 | Incomplete-audit notes, not findings |
| I-111, I-116, I-119, I-122, I-123, I-124 | Clean |
| T-0632 | FIXED (K): `PushSubscriptionController.cs:154-206` returns `VapidKeyStatus.HasPrivateKey` only |
| T-0667 | FIXED (K): `atlas/entry/[slug]/+page.svelte:79-93` + `glossaryMarkedExtension.ts` DOMPurify before `{@html}` |
| T-0678 | FIXED (K): `PushSubscriptionController.cs:20,82-84` `[Authorize]` + `AuthRateLimit(5,1)` |
| T-0614 | FIXED (K): `LocalServersDashboard.svelte:209` uses `getPaged` |
| T-0616 | FIXED (K): `scraperStore.svelte.ts:342` uses `getPaged` |
| T-0624 | FIXED (K): `adaptiveLearningStore.svelte.ts:424-429` uses `getPaged` |
| T-0631 | FIXED (K): `apiService.ts:4421-4436` pages through all users |
| T-0621 | FIXED (K): `admin/scrapers/[id]/+page.svelte:345` null-coalesces |
| T-0659 | FIXED (K): `app/profile/+page.svelte:213-229` calls real unlink |
| T-0660 | FIXED (K): `app/settings/+page.svelte:283` sends weeklyDigest |
| T-0661 | FIXED (K): no scraper toggles under `routes/app/notifications/` |
| T-0634 (webhook half) | Refuted by orchestrator: `SubscriptionCheckoutService.cs:317,392,467,553` skip non-Stripe rows; residual → FIND-066 |

## Unverified prior-ledger items

Pending items in `autonomy/BACKLOG.md` (91) that no report re-verified at HEAD. Items re-verified elsewhere map to findings: T-0638→FIND-023, T-0617→FIND-019, T-0618→FIND-019, T-0675→FIND-002, T-0647→FIND-005, T-0652→FIND-005, T-0656→FIND-022, T-0657→FIND-022, T-0669→FIND-038, T-0670→FIND-064, T-0620→FIND-020, T-0663→FIND-025, T-0662→FIND-065, T-0471→FIND-010, T-0666→Dropped. Re-verified by K (.elevation/recon/K-ledger-verify.md): T-0665→FIND-069, T-0633→FIND-070, T-0668→FIND-071, T-0676→FIND-072, T-0679→FIND-073, T-0680→FIND-074, T-0681/T-0682/T-0683/T-0684→FIND-075, T-0629→FIND-076, T-0685→FIND-005, T-0634→FIND-066; FIXED ones are in Dropped. Remaining security-titled items still unverified: T-0673 (forgot-password enumeration), T-0674 (submission rate limit).

- T-0619 — Bulk scrapers Export/Import + Duplicate writes PascalCase keys; re-import drops every field
- T-0640 — Quality analytics — frontend reads nested .metrics, backend DTO flat
- T-0641 — System Config 'Reset all to defaults' never touches LLM
- T-0648 — Boat listing detail page never subscribes to PriceUpdateHub
- T-0688 — Kill /Sub*/ partial-class god-classes via interface segregation
- T-0458 — /app/alerts row actions Snooze/Edit/Settings are dead buttons
- T-0459 — /app/favorites Boat Models tab: model cards not clickable
- T-0599 — Frontend SemVer-major upgrades for npm audit advisories
- T-0600 — /admin/config/ai/fixtures pipeline status doesn't update without Refresh
- T-0601 — /admin/config/ai/fixtures Run History shows "NaNh NaNm" and "Never"
- T-0602 — /admin/config/ai/infrastructure Docker engines never auto-probed
- T-0606 — Fixture pipeline UI doesn't reflect run start until Refresh
- T-0607 — Fixture pipeline Run History 'NaNh NaNm' / 'Never'
- T-0608 — Infrastructure tab serves multi-day-stale Docker engine probe data
- T-0610 — Admin scrollspy misses last section; most long pages lack scrollspy
- T-0615 — Backend restart floods admin UI with 502s, no reconnecting banner
- T-0623 — Enrichment realtime broadcasts to SignalR group 'Admins' nothing joins
- T-0625 — Adaptive Learning Rejections tab cards read keys backend never emits
- T-0628 — Adaptive Learning Dashboard tab no Refresh/last-updated/error surface
- T-0630 — Enrichment moderation queue counter reads only current page
- T-0635 — System Jobs delete uses native confirm()
- T-0636 — Database 'Reset everything' gated only by single-click Continue
- T-0639 — Subscriptions per-user 'Update Plan' applies instantly, no confirmation
- T-0642 — Scrapers analytics Hourly Run Distribution normalized per bar
- T-0643 — Scrapers analytics hourlyRunStats hardcoded [] in store
- T-0644 — DataVolumeChart on /admin/analytics never re-renders after mount
- T-0649 — Price-change SignalR toast hardcodes $
- T-0650 — Globe page fetches 500 boats in onMount without AbortSignal
- T-0651 — Specifications page filter dropdowns truncate after 500 boat models
- T-0658 — Profile page promises 'Settings > Security' email change form that doesn't exist
- T-0671 — Atlas content invisible to Google/unauthenticated visitors
- T-0672 — /reset-password client password policy diverges from /register
- T-0673 — /forgot-password leaks success vs failure differentiation
- T-0674 — Submissions no per-user rate limit; /app/submit-model dead CTA
- T-0686 — SignalR broadcasts originate from HTTP controllers in Semantic*
- T-0603 — /admin/config/ai collapse Infrastructure and Managed instances tabs
- T-0604 — Admin jump-to-section nav audit
- T-0605 — Production-polish audit sweep
- T-0609 — Consolidate Infrastructure tab into Managed instances
- T-0611 — Admin sidebar 'LLM (5m)' error rate >100%
- T-0612 — Managed instances CPU/Mem columns always '—'
- T-0613 — Hangfire 216 failed jobs triage
- T-0622 — Model-lab leaderboard .toFixed()/.toLocaleString() without null guards
- T-0626 — Adaptive Learning Events filter eventTypes vs eventType binding
- T-0627 — Adaptive Learning Insights dismiss state per-component
- T-0637 — System Jobs page polls instead of SchedulingHub.JobStatusChanged
- T-0645 — Settings Import-Export no file-size cap
- T-0646 — Analytics response-time bar hardcoded 5000ms ceiling
- T-0653 — Comparison page renders '$0/ft' when price null
- T-0654 — Market analysis filter calls Pro-only loaders during auth hydration race
- T-0655 — Boats list JSON.stringify entire array on every keystroke
- T-0664 — Invoice amounts may render in cents; locale hardcoded en-US

## Reconciliation

| report id | → |
|---|---|
| A-01 | FIND-058 |
| A-02 | FIND-013 |
| A-03 | FIND-058 |
| A-04 | FIND-014 |
| A-05, A-06 | FIND-013 |
| A-07 | FIND-068 |
| A gate warnings | FIND-063 |
| B-01, B-02, B-03, B-04, B-05 | FIND-049 |
| B-06 | FIND-017 |
| B-07, B-08, B-09 | FIND-049 |
| B-10, B-11 | FIND-050 |
| B-12, B-13 | FIND-049 |
| B-14 | FIND-053 |
| B-15 | FIND-067 |
| B-16 | FIND-004 |
| B-17 | FIND-045 |
| B-18, B doc-drift (callback_publisher) | FIND-067 |
| B-19 | FIND-049 |
| B-20, B-21 | FIND-017 |
| B-22 | FIND-049 |
| B-23 | FIND-012 |
| B-24 | dropped |
| B-25 | FIND-018 |
| B-26 | FIND-003 |
| B-27 | FIND-044 |
| B-28, B-29 | dropped |
| C 2a MemoryCache:481 | FIND-029 |
| C 2a other no-throw | FIND-057 |
| C 2b | FIND-057 |
| C 2e | FIND-030 |
| C 2f, C 2g | FIND-029 |
| C coverage | FIND-032 |
| C E2E unused steps/page objects, C §6 | FIND-058 |
| C-01 | FIND-067 |
| C-02 | FIND-058 |
| C real sleeps, C PYTHON_TEST_MODE unbalanced | FIND-057 |
| C-part named no-assert / not-None | FIND-029 |
| C-part other no-assert / not-None / try-except | FIND-057 |
| C-part production PYTHON_TEST_MODE | FIND-012 |
| C-part coverage (main.py, poller) | FIND-032 |
| D-01 | FIND-053 |
| D-02 | FIND-036 |
| D-03 … D-09 | FIND-053 (D-03 also FIND-005) |
| D-10 | dropped |
| D-11 … D-19 | FIND-053 |
| D-20, D-21 | dropped |
| E-01, E-02, E-03, E-04 | FIND-009 |
| E-05 … E-09 | FIND-056 |
| E-10, E-11, E 82-site census | FIND-010 |
| E-12 | FIND-007 |
| E-13 | FIND-016 |
| E-14 | dropped |
| E-15 | FIND-007 |
| E-16 | dropped |
| E-17 | FIND-041 |
| E-18, E-19, E-20 | dropped |
| E-21 | FIND-010 |
| E-22, E-23 | FIND-008 |
| E-24, E-25, E ConfigurationAuditService:263 | FIND-055 |
| E-26 | FIND-011 |
| F-01, F-02, F-03 | FIND-001 |
| F-04 | dropped |
| F-05, F-06, F-07, F-08 | FIND-002 |
| F-09 | dropped |
| F-10 | FIND-040 |
| F-11 | FIND-015 |
| G-01, G-02 | FIND-028 |
| G-03, G-04, G-05, G-06 | FIND-027 |
| G-07 | FIND-028 |
| G-08 | FIND-027 |
| G-09, G-10 | FIND-028 |
| G-11 | FIND-041 |
| G-12, G-13 | FIND-026 |
| H-01 | FIND-023 |
| H-02 | FIND-062 |
| H-03, H-04 | FIND-024 |
| H-05 | FIND-041 |
| H-06, H-07 | FIND-024 |
| H-08 | FIND-045 |
| H-09, H-10 | FIND-024 |
| H-11 | FIND-067 |
| H-12, H-13, H-14 | FIND-047 |
| H-15 | FIND-023 |
| H-16 | FIND-067 |
| H-17 | FIND-045 |
| H-18, H-19, H-20 | FIND-046 |
| H-21 | dropped |
| H-22 … H-28 | FIND-068 |
| H-29 | FIND-048 |
| H-30, H-31, H-32 | FIND-044 |
| H-33 … H-42 | FIND-062 |
| H-43, H-44, H-45 | FIND-025 |
| H-46 | FIND-041 |
| H-47, H-48 | FIND-047 |
| H-49 | FIND-067 |
| H-50 | FIND-037 |
| H-51, H-52, H-53 | FIND-041 |
| H-54, H-55 | FIND-045 |
| H-56 | FIND-019 |
| H-57 | FIND-009 |
| H-58, H-59 | FIND-045 |
| H-60 | FIND-037 |
| H-61 | FIND-004 |
| H-62 | FIND-044 |
| H-63 | FIND-041 |
| H-64 | FIND-001, FIND-043 |
| H-65 … H-71 | FIND-043 |
| H8-01 | FIND-023 |
| H8-02 | dropped |
| H8-03 | unverified (T-0643) |
| H8-04 | FIND-019 |
| H8-05 | FIND-002 |
| H8-06 | unverified (T-0688) |
| H8-07 … H8-11 | dropped |
| H8-12, H8-13 | FIND-030 |
| H8-14 … H8-18 | dropped |
| H8-19 | FIND-066 |
| H-part-di-orphans | FIND-041 |
| H-part-routes-a844 / batches / F / rest | FIND-043 (bulk-scrape → FIND-044) |
| I-01 … I-06 | dropped |
| I-07 | FIND-051 |
| I-08 | FIND-037 |
| I-09 … I-40 | FIND-051 |
| I-41 … I-63 | FIND-050 |
| I-64 … I-85 | FIND-052 |
| I-86 … I-93 | FIND-054 |
| I-94, I-95 | FIND-049 |
| I-96 … I-106 | FIND-054 |
| I-107 | FIND-047 |
| I-108 | FIND-049 |
| I-109 | FIND-054 |
| I-110 | dropped |
| I-111 | dropped |
| I-112 … I-115 | FIND-054 |
| I-116 | dropped |
| I-117, I-118 | FIND-054 |
| I-119 | dropped |
| I-120 | FIND-050 |
| I-121 … I-124 | dropped |
| ns #1 | dropped |
| ns #2 | FIND-032 |
| ns #3 | FIND-048 |
| ns #4 | dropped |
| ns #5 | FIND-034 |
| ns #6 | FIND-033 |
| ns #7 | FIND-020 |
| ns #8 | FIND-034 |
| ns #9 | FIND-020 |
| ns #10 | FIND-002 |
| ns #11 | FIND-005 |
| ns #12 | FIND-002 |
| ns #13 | FIND-022 |
| ns #14 | FIND-002 |
| ns #15 | FIND-022 |
| ns #16 | FIND-002 |
| ns #17 | FIND-025 |
| ns #18 | FIND-006 |
| ns #19 | FIND-034 |
| ns #20 | FIND-065 |
| ns #21 | FIND-033 |
| ns #22 | FIND-020 |
| ns #23 | FIND-033 |
| ns #24 | FIND-020 |
| ns #25 | FIND-034 |
| ns #26 | FIND-018 |
| ns #27 | FIND-059 |
| ns #28 | FIND-005 |
| ns #29 | FIND-059 |
| ns #30 | FIND-034 |
| ns #31 | FIND-059 |
| ns #32 | FIND-021 |
| ns #33 | FIND-033 |
| ns #34 | FIND-019 |
| ns #35 | FIND-059 |
| ns #36 | FIND-033 |
| ns #37 | FIND-042 |
| ns #38 | FIND-038 |
| ns #39 | FIND-042 |
| ns #40 | FIND-064 |
| ns #41 | FIND-035 |
| ns #42 | FIND-039 |
| ns #43, #44 | FIND-035 |
| ns #45, #46 | FIND-061 |
| ns #47 | FIND-034 |
| ns #48 | FIND-064 |
| ns #49 | FIND-042 |
| ns #50 | FIND-021 |
| ns #51 | FIND-042 |
| ns #52 … #56 | FIND-035 |
| ns #57 | FIND-061 |
| ns #58 | FIND-059 |
| ns #59 | FIND-061 |
| ns #60 … #63 | FIND-059 |
| ns #64 … #70 | FIND-060 |
| ns #71 | FIND-042 |
| ns #72 | FIND-059 |
| ns #73 | FIND-042 |
| ns #74 | FIND-060 |
| ns #75 | FIND-035 |
| ns #76 | FIND-061 |
| ns #77 | FIND-058 |
| ns #78, #79 | FIND-030 |
| ns #80, #81, #82 | FIND-031 |
| ns #83 … #87 | FIND-030 |
| ns #88 | FIND-022 |
| ns #89 | FIND-033 |
| K T-0665 | FIND-069 |
| K T-0633 | FIND-070 |
| K T-0668 | FIND-071 |
| K T-0676 | FIND-072 |
| K T-0679 | FIND-073 |
| K T-0680 | FIND-074 |
| K T-0681, T-0682, T-0683, T-0684 | FIND-075 |
| K T-0629 | FIND-076 |
| K T-0685 | FIND-005 |
| K T-0634 | FIND-066 (webhook half refuted) |
| K T-0632, T-0667, T-0678, T-0614, T-0616, T-0624, T-0631, T-0621, T-0659, T-0660, T-0661 | dropped (FIXED) |

## Phase 1 addendum — flow-derived findings verified by the orchestrator (2026-09-13, HEAD 2c494650)

Phase 1 was cut short by coordinator order. All 12 flows were traced (Opus, code-derived); only F1, F2, F3 (anonymous
parts), F10 (non-admin parts) and F4 (partial) were browser-walked. Every entry below was checked by the orchestrator
against the code; `walked` means a Sonnet headless walk also reproduced it. Full evidence: `FLOWS.md` and
`.elevation/orchestrator-notes.md` (local). The summary counts at the top of this file do not include this addendum.

### Widened existing findings
- **FIND-001** also covers `Controllers/Semantic/SemanticIntelligenceLearningController.cs:31-34,420` (`POST learning/scrapers/{id}/optimize`, bare [Authorize]) and `Controllers/Semantic/SemanticIntelligenceController.cs:261` (`POST analysis/{id}/cancel`, no ownership). Walked: non-admin `GET /api/scrapers` 200 and `POST /api/scrapers/admin/scrapers/999999/stop` 404 (business logic reached). The fix must sweep every admin write under bare [Authorize].
- **FIND-002** also covers `Hubs/RecommendationHub.cs:121-125` `JoinRecommendationGroup(groupName)` (join another user's `User_{id}` group) and hub connections auto-joining the SemanticIntelligence group (F11).
- **FIND-006** widened: `frontend/src/routes/app/deals/+page.svelte:163` hardcodes `sortDirection: 'desc'` and `:245-247` re-sorts by dealScore, so every sort option renders the same order ("Price: Low to High" sends desc).
- **FIND-071** widened: SPA also writes a JS-readable `auth_token` cookie (`frontend/src/lib/services/apiService.ts:1848`) accepted by the backend (`Infrastructure/JwtRequestTokenResolver.cs:20`) for every session. Walked.

### FIND-077 — Per-run scraper cancel never signals Python and has no UI
- **Where:** `Controllers/Scrapers/ScraperRunController.cs:455-521` via `_runControl` never calls `IScraperCancellationSignal.RequestCancelAsync` (only caller `ScraperLifecycleController.cs:61,82`, Python-only); no UI calls `apiService.stopScraperRun` (`apiService.ts:4053`); Python detects cancel only via the Redis key (`scraper_service/cancellation/poller.py:53,102`).
- **Severity:** P2 · **Kind:** correctness · **Flows:** F10 · **Depends:** FIND-004 · **Verified:** code

### FIND-078 — Session-revoking actions sign out the user who performed them
- **Where:** `Controllers/Users/AuthController.cs:925,939` (revoke-other-sessions revokes all refresh tokens incl. caller's, returns a replacement) ignored by `frontend/src/routes/app/settings/+page.svelte:395-402`; stored token read at `lib/stores/authStore.svelte.ts:328-332`. Change-password returns `{}` while revoking the current session → 401 storm and 429 on refresh.
- **Severity:** P1 · **Kind:** correctness · **Flows:** F2 · **Verified:** code + walked (refresh returns HTTP 200 `success:false INVALID_TOKEN`)

### FIND-079 — "Sign out other sessions" leaves later-issued access tokens valid
- **Where:** cutoff = caller's `iat - 1` (`Controllers/Users/AuthController.cs:902-918`); middleware rejects `iat <= cutoff` (`Program.cs:393`). A token issued after the caller's current token survives to TTL (~1 h).
- **Severity:** P1 · **Kind:** hardening · **Flows:** F2 · **Verified:** code + walked (second session's access token still 200 after revoke)

### FIND-080 — Deactivating an account does not end access
- **Where:** self-delete sets only domain `User.IsActive` (`Controllers/Users/AuthController.cs:970-980`) while login/OAuth check `ApplicationUser.IsActive` (`Models/Auth/ApplicationUser.cs:22`; `Managers/Concrete/UserManager.cs:111`; `Services/Users/OAuthSignInService.cs:161`); `UserManager.RefreshTokenAsync` (`:370-441`) issues tokens with no IsActive/lockout check and admin disable/lock sets no JWT cutoff; public voyage share links of deleted users stay live (F9).
- **Severity:** P1 · **Kind:** hardening · **Flows:** F2, F9, F12 · **Verified:** code + walked (deleted account still passes password and reaches MFA)

### FIND-081 — OAuth sign-in bypasses two-factor authentication
- **Where:** `Services/Users/OAuthSignInService.cs:166-172` issues a full session with no `TwoFactorEnabled`/`TwoFactorRequired` check; password login enforces both (`Managers/Concrete/UserManager.cs:131-182`).
- **Severity:** P1 · **Kind:** hardening · **Flows:** F2 · **Verified:** code (no OAuth provider configured in dev — not walkable)

### FIND-082 — Annual billing is offered but always charged monthly
- **Where:** `frontend/src/routes/pricing/+page.svelte:12,118,136` and `routes/checkout/+page.svelte:37,151-154` (annual = monthly×10); `Controllers/Users/SubscriptionController.cs:476-491` passes only PlanId; `Services/Users/SubscriptionCheckoutService.cs` resolves one price per plan (`GetStripePriceIdAsync(planId)`), no interval in the backend.
- **Severity:** P1 · **Kind:** correctness · **Flows:** F6 · **Verified:** code

### FIND-083 — A subscriber can check out again; the first Stripe subscription is orphaned and keeps billing
- **Where:** no active-subscription guard in `SubscriptionController.CreateCheckoutSession` or `SubscriptionCheckoutService.CreateCheckoutSessionAsync`; completion overwrites `existingSub.StripeSubscriptionId` (`Services/Users/SubscriptionCheckoutService.cs:202`).
- **Severity:** P1 · **Kind:** correctness · **Flows:** F6 · **Verified:** code

### FIND-084 — The anonymous browse journey dead-ends
- **Where:** pagination always requests page 1 (`frontend/src/routes/boat-listings/+page.svelte:253,583,587`); listing cards link to `/app/boat-listings/{id}` because the page passes no `detailHref` (`:556-570`, default at `lib/components/common/BoatCard.svelte:146`) → /login; "Browse Models" `/boats` redirects back to `/boat-listings`; favorite/compare/contact CTAs on public listing detail throw Svelte `effect_update_depth_exceeded` and never open the signup prompt (root cause not yet located).
- **Severity:** P1 · **Kind:** flow-completion · **Flows:** F1, F3 · **Verified:** code + walked (all four)

### FIND-085 — Pending and rejected user-submitted listings are publicly readable
- **Where:** `GET /api/boatlistings/{id:int}` is [AllowAnonymous] (`Controllers/Boats/BoatListingsController.cs:69-82`) → `Managers/Concrete/Boats/BoatListingDetailsManager.cs:48-57` → repository `GetByIdAsync` with no `SubmissionStatus` filter; no EF query filter on BoatListing; `SubmissionStatus` is filtered only inside submission/moderation services. Ids are sequential; seller contact fields are included. Search-results exposure not yet confirmed.
- **Severity:** P1 · **Kind:** correctness · **Flows:** F7, F3 · **Verified:** code

### FIND-086 — Public voyage share snapshot leaks private activity text
- **Where:** `Services/Journey/JourneySnapshotManager.cs:203-213` redacts location and boat title but copies raw `Title`/`Subtitle`; collectors build these from private data, e.g. `FinancingInquiryCollector.cs:78-81` ("Provisioning requested for <listing title>", "$<monthly>/mo estimate · <n>yr term"). The anonymous snapshot endpoint returns them.
- **Severity:** P1 · **Kind:** correctness (privacy) · **Flows:** F9 · **Verified:** code

### FIND-087 — Requests retried after token refresh return the raw envelope as data
- **Where:** `frontend/src/lib/services/apiService.ts:2128-2134` returns `retryData as T` while the normal path unwraps `data.data` (~`:2239`). Any call that crosses access-token expiry gets the wrong shape (blank lists / thrown errors).
- **Severity:** P1 · **Kind:** correctness · **Flows:** all · **Verified:** code

### FIND-088 — Admins can grant themselves SuperAdmin
- **Where:** `Controllers/Users/UserRolesController.cs:23` (AdminOrSuperAdmin), `UpdateUserRoles` `:65-78` replaces roles with the posted list, no hierarchy check; `Controllers/Users/UserController.cs:28` same gate for password reset / email change of SuperAdmins.
- **Severity:** P1 · **Kind:** hardening · **Flows:** F12 · **Verified:** code

### Verified P2/P3 additions
| Id | Title | Sev | Flows | Evidence | Verified |
|---|---|---|---|---|---|
| FIND-089 | OAuth email-match auto-links to accounts whose email is unconfirmed | P2 | F2 | `OAuthSignInService.cs:56-73`; prod `RequireConfirmedEmail` via `Extensions/SecurityServiceCollectionExtensions.cs:153` (Program.cs:322-325) | code |
| FIND-090 | Listing search page/pageSize unbounded (`page=0` → 500) | P2 | F1, F3 | `DTOs/Boats/BoatListingSearchRequest.cs:57`, `BoatSearchRequest.cs:90`; clamps ad hoc elsewhere | code + walked |
| FIND-091 | LLM endpoints lack entitlement and rate limits (analytics narrative, Bosun) | P2 | F5, F8 | `Controllers/Analytics/MarketController.cs:25-30,130`; `AnalyticsController.cs:15-19` | code |
| FIND-092 | Markdown rendered via {@html} without the shared sanitiser (public atlas reader, Bosun chat) | P2 | F1, F8 | `routes/learn/[slug]/[entry]/+page.svelte:37,158` vs `routes/app/atlas/entry/[slug]/+page.svelte:93` | code |
| FIND-094 | Free-plan caps not enforced server-side: 6th and 7th favorite accepted (header "7/5"); alert and saved-search caps likewise (NEW-F4-02); alert editor accepts a negative price-drop amount | P2 | F4 | walk F4 (favorites 200 ×2 past cap; NEW-W4-01) | walked |
| FIND-093 | Non-admin visiting /admin/* is silently redirected with no message; anonymous /app/* renders the shell and fires 401s first | P3 | F3, F10 | walk F10, F3 | walked |

### P1 suspicions NOT verified (code-derived traces only — carry to the targeted sweeps)
NEW-F7-01 (buyers cannot see seller contact on approved listings), NEW-F6-01 (all `/api/subscription/*` 500 without a Stripe key), NEW-F6-04 (success page races the webhook), NEW-F6-05 (failed cancel shown as success), NEW-F6-07 (failed renewal silently drops to Free), NEW-F5-06 (stale plan after MFA login/upgrade).

## Cycle 2 addendum — auth/authz + billing sweep (2026-09-13, HEAD f14e550e)

Sources:
- `.elevation/c2/verify-authz-surface.md` (V1)
- `.elevation/c2/verify-session-billing.md` (V2)
- orchestrator spot-checks, recorded in `.elevation/c2/notes.md`

Fix slices are in REFACTOR_PLAN.md.

### Re-verification of existing entries
- **FIND-001** is re-verified and widened. It also covers:
  - `ScraperPythonController` reads (health/workers/status/logs/export)
  - `ScraperAdminController.GetAdminWorkersStatus:162`
  - the `SemanticIntelligenceLearningController` GETs :59, :104, :125, :204, :290, :318, :345, :376, :398
  - `SemanticIntelligenceAdminController` :129, :162, :177
  - `SemanticIntelligenceController` :110, :277
  - `ScraperManagementController.GetAllScrapers:57` and `ExploreWebsite:479`, an SSRF-adjacent URL fetch
- **Correction to cycle 1:** "ScraperPythonController has zero callers" is wrong. The SPA calls python-workers list/start/stop/status/stop-all/pause-all/resume-all (`apiService.ts:3910-4120`), plus python-validate, learning optimize and scraper toggle/bulk/explore, all from /admin pages. The fix is a role gate, not deletion. `POST analysis/{id}/cancel` has no caller and is deleted.
- **FIND-002** is re-verified and widened:
  - PriceUpdateHub: 10 ungated client-invokable broadcasts (166, 178, 190, 202, 214, 253, 297, 392, 410, 539).
  - RecommendationHub: 7 (133, 155, 161, 171, 182, 192, 198). `SendPersonalizedRecommendations` also overwrites the victim's `recommendations_{userId}` memory cache.
  - `NotificationHub.SendScraperNotification:482` and `SchedulingHub.SendBatchJobUpdates:294`.
  - `RecommendationHub.ClearUserCache:578` checks "Admin" only.
- **FIND-069** is re-verified (V2 plus the orchestrator reading `AuthOAuthController.cs:314-339`). `JwtRequestTokenResolver` authenticates only `link-challenge`, so on the real redirect `callerId` is always empty and the `Forbid()` branch is dead code.
- **FIND-088** is widened:
  - `UserController.UpdateUser:314-369`, a second path to grant SuperAdmin.
  - `UserController.DeleteUser:407-476`, where an Admin can delete a SuperAdmin.
  - ~~`UserBulkController.cs:71`~~ refuted by the W1 characterization test: `BulkDeleteUsers` already skips SuperAdmin targets.
  - `UserRolesController` `ResetPassword:96-122`, `SendPasswordResetEmail:181`, `LockUser:221`, `UnlockUser:245`.
- **FIND-070, 078, 079, 081, 082, 083, 085, 086, 087, 089, 071, 074** are re-verified at code. FIND-085 and FIND-086 were also spot-checked by the orchestrator.
- **Characterization results for FIND-069, 078, 079, 080, 081, 085, 086, 089, 097 and 098.** The pins are `Tests/Integration/Security/{SessionLifecycle,OAuthLink}CharacterizationTests.cs`; they use real tokens, the real revocation stores and the production JwtBearer scheme.
  - FIND-079 today: sign-out-others sets the cutoff to the caller's `iat` − 1 s. A session that logged in after the caller keeps a working token.
  - FIND-085's route is `GET /api/listings/{id}`, not `/api/boatlistings`.
  - FIND-080: `IUserAdminService.SoftDeleteUserAsync`, the only admin path that sets both `IsActive=false` and `IsDeleted`, has no HTTP caller. The admin disable users can reach is `UserRolesController.LockUser`. It writes no access-token cutoff and revokes no refresh token, so a locked user's existing token stays 200 and refresh still issues new tokens (pinned by `CURRENT_AdminLockUser_ExistingAccessTokenStill200_AndRefreshSucceeds_FIND080`).
  - FIND-097: refusing to revoke another user's session is correct on ownership, but returns HTTP 200 with a `success:false`/`NOT_FOUND` body instead of 404.
- **FIND-080** is re-verified in four parts:
  1. Self-delete flips the domain `User.IsActive`, not `ApplicationUser.IsActive`, so login still works.
  2. `RefreshTokenAsync` checks no account state.
  3. Admin soft-delete sets no access-token cutoff.
  4. Share links ignore owner state.
- **FIND-040** is partially verified. The whole-prefix exclusion is real, but no cookie-authenticated `/api/auth` write exists today, so it is fragile rather than exploitable. It stays P2.
- **FIND-066** is absorbed by FIND-105.

### New findings
| Id | Title | Sev | Flows | Evidence | Verified |
|---|---|---|---|---|---|
| FIND-095 | `checkout.session.completed` queries the unmapped computed `UserSubscription.IsActive`; EF cannot translate it, so a paid checkout is never recorded | P0 (verified by test: `BillingCharacterizationTests.CURRENT_HandleCheckoutSessionCompleted_ThrowsTranslationFailureOnIsActive_FIND095`; the SQL Server provider gives the same translation failure) | F6 | `SubscriptionCheckoutService.cs:197-198`; `Models/Subscription/UserSubscription.cs:176` (expression-bodied, no setter, not in `UserSubscriptionMap`) | code |
| FIND-096 | A real checkout adopts a live admin-grant row without resetting `Source`, so every later Stripe webhook for that subscription is skipped (cancel, renewal, payment failure) | P1 | F6, F12 | `SubscriptionCheckoutService.cs:200-213` vs `:317-323,392-398,467-474`; `AdminSubscriptionsController.cs:265-282` | code (reachable only once FIND-095 is fixed or disproven) |
| FIND-097 | Revoking a session in the session list is cosmetic: the device's access and refresh tokens keep working | P1 | F2 | `AuthSessionsController.cs:98-160` (only `UserSession.IsActive=false`); ownership filter present (cross-user sub-claim refuted) | code |
| FIND-098 | Logout signs out every device (per-user refresh revoke + cutoff) | P2 | F2 | `AuthController.cs:421-442` → `UserManager.RevokeRefreshTokenAsync:739-750` | code |
| FIND-099 | Checkout success verify-session returns 403 for new subscribers and the old plan for upgraders until the webhook lands | P1 | F6 | `BillingController.cs:140-150` (matches customer, not `session.SubscriptionId`) | code |
| FIND-100 | A failed cancel is shown as cancelled (local state mutated + "Subscription Cancelled" toast on every failure, no test-mode gate) | P1 | F6 | `routes/app/billing/+page.svelte:154-191` | code |
| FIND-101 | `past_due` subscribers are treated as Free immediately (no grace) | P1 | F6 | `SubscriptionLifecycleService.cs:58-60`; `SubscriptionEnforcementService.cs:280-287`; `SubscriptionController.cs:97-98` | code |
| FIND-102 | Payment-method endpoints parse the GUID user id as int: list is always empty, update/setup 500 | P1 | F6 | `PaymentService.cs:581-586,633-640`; `SubscriptionController.cs:390,420,450` | code |
| FIND-103 | Downgrade swaps the price immediately with proration while the UI promises end of period | P1 | F6 | `SubscriptionLifecycleService.cs:339-384`; `billing/+page.svelte:273` ("Basic cannot downgrade" sub-claim not located) | code |
| FIND-104 | Internal `test-favorites-limit-50` $0 plan is purchasable by any user and created as a real Stripe product | P1 | F6 | `SubscriptionPlanCatalog.cs:147-166`; `SubscriptionCheckoutService.cs:64-72`; `SubscriptionStripeContext.cs:217,268` | code |
| FIND-105 | Admin plan change overwrites real Stripe-backed rows with no Stripe call and no audit entry; new grants carry fake `admin_*` Stripe ids | P1 | F6, F12 | `AdminSubscriptionsController.cs:237-299` | code |
| FIND-106 | `subscription.updated` never syncs `PlanId`; handler commit and processed-event marker are separate commits (replays duplicate history) | P2 | F6 | `SubscriptionCheckoutService.cs:292-367`; `SubscriptionController.cs:580-589,646-664` | code |
| FIND-107 | Without a Stripe key, `PaymentService` throws in its constructor and every SubscriptionController action 500s, including anonymous `/plans` | P2 | F6 | `PaymentService.cs:34,68-76`; `SubscriptionController.cs:35,48,67` | code |
| FIND-108 | `authStore.user.subscription` is a login-time snapshot; only Settings refreshes it, so upgrades and MFA logins show a stale plan | P2 | F5, F6 | `authStore.svelte.ts:451`; `subscriptionStore.svelte.ts:685-710` (sole caller `settings/+page.svelte:175`) | code |
| FIND-109 | Three public reads are anonymous by omission (no attribute; no fallback policy): `BoatListingStatsController` GetMarketStats/GetFilterOptions, `BoatListingDealsController.GetTopDeals` | P3 | F1 | `BoatListingStatsController.cs:35,76`; endpoint inventory `NONE` rows (`Tests/Unit/Security/endpoint-authorization.approved.txt`) | code + inventory test |
| FIND-110 | `/api/subscription/webhook` is not in the CSRF middleware's `ExcludedPaths`. Every real Stripe delivery carries no XSRF cookie/header pair, so it is answered 403 `CSRF_VALIDATION_FAILED` before the controller verifies its signature. No webhook is ever processed: no checkout is recorded, and no renewal, cancel or payment failure is applied. FIND-095 sits behind this. | P0 | F6 | `Program.cs:1253-1268`; `Infrastructure/CsrfProtectionMiddleware.cs:111-128`; `SubscriptionController` webhook action | test: `BillingCharacterizationTests.CURRENT_Webhook_StripeShapedDeliveryWithoutCsrfPair_Is403Csrf_HandlerNotInvoked_FIND110`. FIXED (S02): exact `POST /api/subscription/webhook` CSRF exemption; pinned by `BillingCharacterizationTests.FIXED_*_FIND110` and the HTTP smoke `StripeSimulatorHostTests.Smoke_CheckoutThenSignedCompletion_OverHttp_RecordsTheEntitledStripeRow` |

The NEW-F6-01/04/05/07 and NEW-F5-06 suspicions above are now FIND-107, FIND-099, FIND-100, FIND-101 and FIND-108.

### Stripe test seam
There is no `IStripeClient` today. Every Stripe.net service is built with `new XService()` against the global API key:
- `SubscriptionStripeContext.cs:89-96`
- `PaymentService.cs:63-67,105-109`
- `AdminPaymentsController.cs:72,112`

The billing fixes depend on REFACTOR_PLAN S01.
