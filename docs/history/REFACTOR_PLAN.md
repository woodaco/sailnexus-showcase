# REFACTOR_PLAN — SailNexus elevation cycle 2 (auth/authz + billing)

HEAD f14e550e · 2026-09-13 · status: **awaiting coordinator approval** (no production code before approval).
Inputs: FINDINGS.md (incl. cycle-2 addendum FIND-095…FIND-109), BAR.md (X1–X8 + per-finding bars), flows F2 and F6,
`.elevation/c2/verify-authz-surface.md`, `.elevation/c2/verify-session-billing.md`.

24 slices plus one prerequisite (S00). Every slice follows these rules:
- It flips a pinned characterization test (X8).
- It lands green on the unit gate plus its named integration filter, run under `flock .elevation/gate.lock`.
- It is committed by explicit path and pushed to origin main.
- It is logged in CHANGES.md.

Execution: Opus writes serially; Sonnet validates each slice (mutation proof, gates and walks).

## Order and dependencies

```
S00 walker identities ─────────────────────────────── (validation walks for S13–S22, S03, S07–S11)
S01 Stripe simulator ─┬─ S02 ─┬─ S03
                      │        ├─ S04 ─ S10
                      │        ├─ S07
                      │        ├─ S08 (also needs S09)
                      │        └─ S12
                      ├─ S05, S06, S09
S13 ─┬─ S14
     └─ S23 (also needs S18)
S18 ─┬─ S19
     ├─ S20
     └─ S23
Independent: S11, S15, S16, S17, S21, S22, S24   (S15/S16/S17 flip the Phase 3 X1/X3 inventories)
```

Priority order for serial execution:
- **P0 first:** S15 (FIND-001), S16 (FIND-002), S13 (FIND-069), then S01 → S02 (FIND-110 and FIND-095, both P0 and verified by test; together they mean no paid checkout has ever been recorded from a webhook).
- **Then P1s:** S21, S17, S18, S19, S20, S14, S03, S07, S09, S08, S10, S05, S06, S12, S11, S22.
- **Then P2s:** S04, S23, S24.

## Prerequisite

### S00 — Walker identities in Development (validation only, no product code)
- **Why:** Phase 5 walks need Free, Pro and Admin sessions. The only Dev entry point is `POST /api/auth/dev-session` (AuthController.cs:342-419). It requires loopback, Development, and an email listed in `Autonomy:QaTestUsers`, and it assigns no roles.
- **Do:**
  - Add three QA emails through the existing QaTestUsers configuration mechanism in the dev stack (user-secrets or the dev appsettings key; no Program.cs edit).
  - Assign Admin to one of them through the UI as the seeded SuperAdmin, which is an operator action.
  - Give the Pro walker an `AdminGrant` row.
  - Walkers never click Upgrade and never enter Checkout.
- **Bar:** `dev-session` returns a token for each of the three; `/api/auth/me` shows the roles and plan.
- **If blocked:** file a block card "walker identities" (kind needs_input). Walks are skipped and each slice marks its UI verification "not walked".

## Billing (F6)

### S01 — Stripe simulator seam (B0, X7)
- **Findings:** enabler for FIND-082, FIND-083, FIND-095…FIND-107.
- **Files:**
  - `Services/Users/SubscriptionStripeContext.cs:89-96`
  - `Services/Users/PaymentService.cs:63-67,105-109`
  - `Controllers/Admin/AdminPaymentsController.cs:72,112`
  - Stripe DI registration (existing service-collection extension)
  - `Tests/Unit/Billing/Stripe/{FakeStripeHandler,StripeFixtures,StripeWebhookSigner}.cs`
  - `Tests/Unit/Billing/Stripe/fixtures/*.json`
- **Change:**
  - Register one `IStripeClient` (a `StripeClient` built from the configured key and `SystemNetHttpClient`).
  - Construct every Stripe service as `new XService(_stripeClient)`.
  - Delete the process-global `StripeConfiguration.ApiKey` writes.
  - AdminPaymentsController gets its services from DI.
  - Test helpers:
    - A fake `HttpMessageHandler` that matches method and path to recorded JSON.
    - A webhook signer that emits `t=…,v1=HMAC-SHA256(secret, "t.body")`.
    - A `WebApplicationFactory` hook that swaps in the fake client.
- **Bar:** a smoke test runs create checkout → signed `checkout.session.completed` → entitled row, with no network. A unit test fails if any `new …Service()` without a client remains; it is a reflection and source scan over the Stripe service types.
- **Tests:** smoke test and scan test. The existing Moq `ISubscriptionStripeContext` mocks stay only where tests don't need Stripe.
- **Risk:** medium. This is DI-lifetime work: `StripeClient` is a thread-safe singleton.
- **Code-derived (cannot be proven without live test mode):**
  - Fixture JSON shapes come from the Stripe.net 47.3.0 models and the API docs, not recorded traffic.
  - Stripe's webhook delivery ordering and retry timing.

### S02 — Stripe deliveries reach the handler, and checkout-completed resolves the right row (FIND-110 P0, FIND-095 P0, FIND-096)
- **Files:** `Program.cs:1253-1268` (CSRF exclusions; in-plan edit after approval), `Infrastructure/CsrfProtectionMiddleware.cs:133-160`, `Services/Users/SubscriptionCheckoutService.cs:190-267`, `Models/Subscription/UserSubscription.cs:176`, `Services/Users/SubscriptionLifecycleService.cs:143,330,459`, `BillingAndUsageService.cs:183`.
- **Change (FIND-110):**
  - `POST /api/subscription/webhook` is a server-to-server endpoint. It carries no browser cookie, so CSRF double-submit has nothing to protect. It is authenticated by the `Stripe-Signature` HMAC instead.
  - The middleware skips CSRF for exactly this path and method, not a prefix. That skip is valid only because the controller rejects a missing signature (401) or a bad one (400) before any work. Both behaviours are pinned today, and the slice keeps them.
  - This is not an auth exemption. The endpoint was never cookie-authenticated, and the signature check stays mandatory. It is still called out to the owner (Q6), because the standing rule forbids CSRF exemptions made to work around an SPA bug.
- **Change (FIND-095/096):**
  - Replace the unmapped computed `IsActive` inside the LINQ query with a persisted-column predicate (status set plus `CurrentPeriodEnd`) in one shared query extension, `ActiveSubscriptions()`, used by every reader.
  - Resolve the row by `StripeSubscriptionId`, then by (`UserId`, `Source = Stripe`, live status).
  - A live `AdminGrant` row is ended (`EndedAt`, history entry), never overwritten. A new `Source = Stripe` row is created.
- **Bar:**
  - A correctly signed delivery with no CSRF pair reaches the controller. The FIND-110 pin flips from 403 to 200, and the S01 smoke test goes through HTTP, not the service. Unsigned and forged deliveries still get 401 and 400, and any other POST without a pair still gets 403 (contrast test).
  - The webhook test on the in-memory provider and on the SQL translation check passes (the characterization test pins today's exception).
  - After an admin grant followed by a real checkout, there are two rows: the grant is ended, and the Stripe row receives later `subscription.updated`/`deleted` events.
- **Risk:** high (money state). **Depends:** S01.
- **Code-derived:** SQL Server translation. The in-memory provider and SQL Server both reject unmapped members, but the only SQL proof is a Database-category test run in the integration stack.

### S03 — One live subscription per user (FIND-083)
- **Files:**
  - `SubscriptionCheckoutService.CreateCheckoutSessionAsync:50-148` and `HandleCheckoutSessionCompletedAsync`
  - `SubscriptionController.CreateCheckoutSession`
  - `frontend/src/routes/checkout/+page.svelte`
  - `subscriptionStore.svelte.ts`
- **Change:**
  - Refuse checkout with 409 `SUBSCRIPTION_EXISTS` when the user has an active/trialing/past_due Stripe row. The UI routes to plan change.
  - If a second completion still arrives, the rule is: keep the older live subscription and cancel the newer one at Stripe with proration, record history, and notify the user.
- **Bar:** the 409 test passes, and the two-completion race test ends with exactly one live row plus a cancel call recorded by the fake handler.
- **Risk:** high. **Depends:** S01, S02.
- **Code-derived:** Stripe's refund/proration outcome of cancelling the newer subscription.

### S04 — Webhook sync is complete and atomic (FIND-106 / NEW-F6-15)
- **Files:** `SubscriptionController.cs:539-670`, `SubscriptionCheckoutService` handlers.
- **Change:**
  - The handler work and the `ProcessedStripeEvents` insert commit in one transaction. The unique key on event id is the guard.
  - `subscription.updated` maps price → `PlanId` through the catalog. An unknown price logs an error and records `PlanId` unchanged, with a metric.
- **Bar:** a replayed event is a no-op (one history row); a price change updates `PlanId`.
- **Depends:** S01, S02.

### S05 — Interval-aware prices (FIND-082)
- **Files:**
  - `SubscriptionPlanCatalog.cs`
  - `SubscriptionStripeContext.GetStripePriceIdAsync:162-193` and `EnsureStripeProductExists:230-287`
  - checkout DTO, `PricingCard.svelte`, `checkout/+page.svelte`, `subscriptionStore.svelte.ts`
  - billing page interval display
- **Change:**
  - The catalog carries monthly and annual prices per paid plan.
  - Checkout takes `interval`, and the price lookup matches it (no hardcoded `"month"`).
  - The UI shows the row's real interval.
- **Bar:** annual checkout creates a session with the yearly price id (fake-handler assertion); a vitest pins that the interval is passed.
- **Depends:** S01. **Owner Q3:** the annual discount amounts.

### S06 — Purchasable plans only; billing degrades (FIND-104 / NEW-F6-19, FIND-107 / NEW-F6-01)
- **Files:**
  - `SubscriptionPlanCatalog.cs:147-166` (delete `test-favorites-limit-50` from the product catalog and move it to test fixtures)
  - `SubscriptionCheckoutService.cs:64-72`
  - `SubscriptionStripeContext.InitializeStripeProductsAsync`
  - `PaymentService` constructor
  - `SubscriptionController`
- **Change:**
  - A `Purchasable` flag on catalog entries; checkout accepts only public paid plans; product init skips the rest.
  - A missing Stripe key yields a billing-unavailable state (an injected `IBillingAvailability`) instead of a constructor throw.
  - `/plans` serves the catalog, and billing actions return 503 `BILLING_UNAVAILABLE`, which the UI renders.
- **Bar:** tests for internal plan → 400 `PLAN_NOT_PURCHASABLE`, no key → `/plans` 200, and no key → checkout 503 envelope.
- **Depends:** S01. E2E fixtures that use the test plan move to a test-only seeding path in TestFixturesController (already Testing/E2E-gated).

### S07 — The success page tells the truth (FIND-099 / NEW-F6-04, FIND-108 / NEW-F5-06)
- **Files:**
  - `Controllers/Billing/BillingController.cs:103-177`
  - `frontend/src/routes/checkout/success/+page.svelte`
  - `authStore.svelte.ts:451`, `subscriptionStore.svelte.ts:685-710`
- **Change:**
  - Verify-session matches on `session.SubscriptionId`. If the row isn't written yet it returns `{status:"pending"}` (200), never 403.
  - The page polls with bounded backoff, then shows "payment received, activating".
  - Every plan-changing success (checkout success, plan change, cancel, MFA login) calls the one refresh path that writes `authStore.user.subscription`.
- **Bar:** HTTP tests cover pending, upgrade and new-subscriber cases; vitest covers the poll bound and the authStore update.
- **Depends:** S01, S02.

### S08 — Past-due is visible and recoverable (FIND-101 / NEW-F6-07)
- **Files:** `SubscriptionLifecycleService.cs:58-60`, `SubscriptionEnforcementService.cs:280-287`, `SubscriptionController.cs:97-98`, billing page and app shell banner.
- **Change:**
  - The S02 shared `ActiveSubscriptions()` includes `past_due` within a grace window (config, default 7 days from the first failure).
  - Status exposes `pastDue` plus `graceEndsAt`.
  - A banner links to card update (S09).
- **Bar:** an enforcement test at grace−1s keeps Pro and at grace+1s drops to Free; vitest covers the banner.
- **Depends:** S02, S09. **Owner Q4:** the grace length.

### S09 — Card management through Stripe-hosted UI (FIND-102 / NEW-F6-06, FIND-022 billing part)
- **Files:**
  - `PaymentService.cs:581-640` (the GUID/int customer lookup)
  - `SubscriptionController.cs:390-460`
  - billing page payment-method UI
- **Change:**
  - Resolve the Stripe customer from the user's subscription row (keyed by AspNetUserId).
  - Replace the payment-method CRUD with a Stripe Customer Portal session endpoint (`POST /api/billing/portal-session`).
  - Delete `UpdatePaymentMethod`, `GetPaymentMethods`, `CreateSetupIntent` and their PaymentService methods if the portal covers them; no raw card inputs remain in the SPA.
- **Bar:**
  - The portal-session test sees the fake handler receive the right customer.
  - Deleted endpoints are gone from the X1 inventory.
  - A vitest asserts no card input fields are rendered.
- **Depends:** S01. **Code-derived:** Customer Portal configuration (which features it enables) lives in the Stripe dashboard.

### S10 — Downgrade at period end (FIND-103 / NEW-F6-08)
- **Files:** `SubscriptionLifecycleService.UpdateSubscriptionAsync:318-444`, billing page copy (`+page.svelte:273`).
- **Change:**
  - Upgrades apply immediately with `proration_behavior=always_invoice`.
  - Downgrades create a Subscription Schedule that switches price at `current_period_end`.
  - The row records `PendingPlanId` and `PendingChangeAt` (a migration), and the copy shows the real date.
- **Bar:** fake-handler assertions for both paths; the plan stays Pro until the webhook at period end.
- **Depends:** S01, S04. **Owner Q3:** confirm downgrade-at-period-end is the intended product rule.
- **Code-derived:** Subscription Schedule phase behaviour at renewal.

### S11 — A failed cancel never looks cancelled (FIND-100 / NEW-F6-05, X6)
- **Files:** `frontend/src/routes/app/billing/+page.svelte:154-191`.
- **Change:** delete the fake-cancel `else` branch. Failure shows one error, the dialog stays open, and the plan card is unchanged. The success toast moves into the success branch.
- **Bar:** vitest for success → one success toast plus `cancelAtPeriodEnd`, and failure → one error toast plus unchanged state.
- **Independent.** E2E steps that relied on the fake branch switch to the Testing billing fixture.

### S12 — Admin grants are explicit and audited (FIND-105 / NEW-F6-12, absorbs FIND-066)
- **Files:** `Controllers/Admin/AdminSubscriptionsController.cs:237-299`, `IAdminAuditWriter`, `UserSubscription` (nullable Stripe ids for `AdminGrant`, a migration), billing page.
- **Change:**
  - A grant never mutates a `Source = Stripe` row; it returns 409 `STRIPE_SUBSCRIPTION_ACTIVE` with guidance.
  - Grant rows carry null Stripe ids (no `admin_*` fakes).
  - The action is recorded in the admin audit.
  - The user's billing page shows "Complimentary" and hides Stripe actions.
- **Bar:** tests for a Stripe row → 409, grant → audit row plus null Stripe ids, and vitest for the complimentary view.
- **Depends:** S02. **Owner Q2:** whether admins should be able to comp a paying customer (by cancelling at Stripe).

## Authentication and sessions (F2)

### S13 — OAuth link state is server-side and single-use (FIND-069, P0)
- **Files:** `Controllers/Users/AuthOAuthController.cs:288-380`, `Services/Users/OAuthSignInService.cs:187-226`, and a new `IOAuthLinkStateStore` (data-protected, Redis TTL 10 min, single use).
- **Change:**
  - `link-challenge` mints the state for the authenticated caller and stores `{userId, provider, nonce}`.
  - The nonce travels in `AuthenticationProperties.Items` (inside the protected correlation cookie), not in the URL.
  - `link-callback` drops the `userId` query parameter and reads the target from state consumed exactly once.
  - `LinkToExistingUserAsync` is internal to that path.
- **Bar:** BAR FIND-069 (a)–(d) with a fake external auth scheme in TestWebApplicationFactory.
- **Risk:** high (OAuth flow). No `AllowAnonymous` is widened; the callback's remaining anonymity is the OAuth redirect target, justified in the X1 approved file.

### S14 — OAuth honours MFA and never links unconfirmed accounts (FIND-081, FIND-089)
- **Files:** `OAuthSignInService.cs:56-184`, `AuthOAuthController` sign-in callback/exchange, SPA OAuth callback route.
- **Change:**
  - After resolving the user, run the same MFA-required decision as password login (extract the one shared `ISignInPolicy` used by both). It returns the MFA-pending shape and the SPA routes to the MFA page.
  - Email-match linking requires `EmailConfirmed`; otherwise it redirects with `ACCOUNT_EXISTS_SIGN_IN_TO_LINK`.
- **Bar:** tests for MFA user OAuth → pending, MFA complete → session, and unconfirmed email → no `AspNetUserLogins` row.
- **Depends:** S13.

### S15 — Admin writes and admin reads require Admin (FIND-001, P0)
- **Files:**
  - `ScraperManagementController`, `ScraperAdminController`, `ScraperPythonController`
  - `SemanticIntelligenceLearningController` (write :420 plus GETs :59, :104, :125, :204, :290, :318, :345, :376, :398)
  - `SemanticIntelligenceAdminController` :129, :162, :177
  - `SemanticIntelligenceController` :110, :262, :277
  - `BoatListingStatsController` :35, :76 and `BoatListingDealsController.GetTopDeals` (all three `NONE` rows in the inventory; after this slice the inventory has zero `NONE` rows)
  - `Tests/Unit/Security/endpoint-authorization.approved.txt`
- **Change:**
  - Class-level `[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]` on the scraper-management, scraper-admin and scraper-python controllers, which have SPA callers from /admin only.
  - Delete `POST analysis/{id}/cancel`, which has no caller.
  - Gate the learning/semantic admin GETs.
  - Add an explicit `[AllowAnonymous]` to the two public market-stats reads.
  - Remove `RequireSubscriptionFeature(CreateScraper)` from scraper creation if Owner Q1 = remove.
- **Bar:** X1 approved file diff; the Phase 3 User-role pins flip to 403; Admin stays 200.
- **Depends:** Phase 3 W1 tests. **Owner Q1:** the Enterprise "Custom scrapers" promise.

### S16 — Hubs expose no client broadcasts (FIND-002, P0)
- **Files:** `Hubs/PriceUpdateHub.cs`, `Hubs/RecommendationHub.cs`, `Hubs/NotificationHub.cs`, `Hubs/SchedulingHub.cs`, `hub-methods.approved.txt`.
- **Change:**
  - Delete PriceUpdateHub 166, 178, 190, 202, 214, 253, 297, 392, 410, 539.
  - Delete RecommendationHub 121 (`JoinRecommendationGroup`), 133, 155, 161, 171, 182, 192, 198, plus `PreloadRecommendations` if it has no caller.
  - Delete NotificationHub 482 and the no-caller `Send*` siblings (388, 411, 434, 457, 587, 624, 659, 682, 821), after a caller check against the SPA and the server (server fan-out uses `IHubContext`, not hub instances).
  - Delete SchedulingHub 294.
  - `ClearUserCache` requires `AdminOrSuperAdmin`.
  - Every `Join*/Subscribe*` taking a user id refuses anyone other than the caller.
- **Bar:** X3 inventory diff; the fake-`HubCallerContext` pins flip.
- **Depends:** W1 hub tests.

### S17 — Role hierarchy (FIND-088, FIND-070)
- **Files:**
  - `Controllers/Users/UserRolesController.cs`
  - `Controllers/Users/UserController.cs:314-476`
  - `Controllers/Users/UserBulkController.cs:71` (already skips SuperAdmin targets per the W1 pin; move that inline check onto the shared guard)
  - `Controllers/Admin/SystemJobsController.cs:89-176`
  - a new `IRoleHierarchyGuard` in Services/Users
- **Change:** one guard decides whether an actor may act on a target and whether an actor may assign a role set:
  - Only SuperAdmin grants or revokes Admin/SuperAdmin, or resets, locks, deletes or changes the email of a SuperAdmin.
  - No actor raises their own role.
  - Denials return 403 `ROLE_HIERARCHY` plus an audit entry.
  - SystemJobs `trigger`/`retry`/`delete` become `AdminOrSuperAdmin`; GET stays Moderator.
- **Bar:** the W1 pins flip, each verb has a test, and a Moderator gets 403 on the job writes.
- **Owner Q2:** whether an Admin may grant Admin (the plan assumes SuperAdmin only).

### S18 — Session identity: logout and session revoke are per-device and real (FIND-098 / NEW-F2-12, FIND-097 / NEW-F2-13)
- **Files:** `RefreshTokenStore`, `UserSession` model (a migration linking `RefreshTokenFamilyId` and the current `jti`), `AuthController.Logout:421-442`, `UserManager.RevokeRefreshTokenAsync:739-750`, `AuthSessionsController.cs:98-160`, `JwtRevocationStore`.
- **Change:**
  - Each login creates a session with a refresh family; access tokens carry a `sid` claim.
  - `OnTokenValidated` rejects revoked `sid`s: a Redis set with a TTL equal to the access-token lifetime, replacing the per-jti blacklist.
  - Logout revokes the current session only. Session revoke revokes that session's family and `sid`. Revoke-all is the sign-out-others action (S19).
  - Delete the logout-wide `RevokeRefreshTokenAsync(userId)` usage.
- **Bar:** two sessions, logout on A → B still 200; revoke B by id → B access 401 and B refresh fails; another user's session id → HTTP 404 (today it is HTTP 200 with a `NOT_FOUND` body; X6).
- **Risk:** high (every authenticated request). **Depends:** none. Must be walked.

### S19 — Sign-out-others and change-password keep the actor signed in (FIND-078, FIND-079)
- **Files:** `AuthController.RevokeOtherSessions:900-941`, `UserManager.ChangePasswordAsync:456-488`, `AuthController.ChangePassword`, `frontend/src/routes/app/settings/+page.svelte:392-408`, `authStore.svelte.ts`.
- **Change:**
  - Both actions revoke every session except the caller's `sid`. The cutoff is replaced by session revocation, so later-issued tokens on other sessions die too.
  - Change-password also rotates the caller's session and returns a new token pair.
  - The response DTO is `SessionTokensDto`; the SPA stores it through the one authStore token-write function.
- **Bar:** BAR FIND-078/079 tests (later-issued token on B → 401; A's new token → 200); vitest for the store write; a two-context walk.
- **Depends:** S18.

### S20 — One "active" truth (FIND-080, X5)
- **Files:**
  - `AuthController.DeleteAccount:950-1008`
  - `UserManager` login (85-119) and refresh (370-441)
  - `OAuthSignInService.cs:161`
  - `UserAdminService.SoftDeleteUserAsync:177-235`
  - `UserRolesController.LockUser/UnlockUser`
  - `JourneySnapshotManager.GetByTokenAsync:94-104`
  - dev-session
- **Change:**
  - `ApplicationUser` state (IsActive / IsDeleted / lockout) is the single truth.
  - Self-delete sets it (the domain `User.IsActive` is derived or removed).
  - One `IAccountAccessPolicy.CanSignInAsync` is used by password, OAuth, dev-session, refresh and `OnTokenValidated`, the last cached 60 s and invalidated on change.
  - Admin disable/lock/delete revokes all sessions (S18). The reachable admin paths are `UserRolesController.LockUser` and `UserController.DeleteUser`.
  - `IUserAdminService.SoftDeleteUserAsync` has no HTTP caller: `UserController.DeleteUser` switches to it, giving soft delete with an audit entry, and the duplicate hard-delete path is removed. Owner Q2 confirms soft over hard delete.
  - Share snapshots of inactive owners return 404.
- **Bar:** one test per entry point, plus existing-token 401, plus the share link 404.
- **Depends:** S18.

### S21 — One response parser (FIND-087)
- **Files:** `frontend/src/lib/services/apiService.ts:2090-2260`.
- **Change:** the retry-after-refresh path calls the same `unwrapEnvelope(response)` as the normal path; delete the duplicate branch.
- **Bar:** vitest: 401 → refresh → retry returns `data` for `get`, `getPaged` and `post`.
- **Independent.** Lands early; it touches only the frontend.

### S22 — Private listings and share text (FIND-085, FIND-086)
- **Files:** `BoatListingDetailsManager.GetBoatByIdAsync:48-57`, listing search/list repositories, `JourneySnapshotManager.cs:199-215`, timeline collectors.
- **Change:**
  - Detail and search apply one `VisibleTo(principal)` specification: approved listings for everyone, plus owner and moderator rows.
  - Snapshot titles come from a per-event-type public title map built from structured fields; there is no raw `Title`/`Subtitle` copy.
- **Bar:** detail and search tests for anon/other/owner/moderator; a payload test for every collector type (no currency, terms or listing titles).

### S23 — Token storage and the CSRF exemption list (FIND-071, FIND-040)
- **Files:** `authStore.svelte.ts`, `apiService.ts:1840-1890`, `Infrastructure/JwtRequestTokenResolver.cs`, `Program.cs:1253-1268` (CSRF exclusions; in-plan edit after approval), `AuthController` refresh.
- **Change:**
  - The refresh token moves to an HttpOnly, Secure, SameSite=Strict cookie scoped to `/api/auth/refresh-token`, CSRF-protected by the existing double-submit.
  - The access token lives in memory only; the `auth_token` JS cookie is deleted.
  - `link-challenge` becomes a POST returning the provider URL (S13 state), so the cookie token path in `JwtRequestTokenResolver` is deleted.
  - The CSRF exclusion becomes an exact-path list of pre-auth routes.
  - A unit test enumerates cookie-authenticated `/api/auth/*` writes and fails if one is exempt.
- **Bar:** as in BAR FIND-071/040, plus a reload walk that stays signed in.
- **Depends:** S13, S18. **Risk:** high. **Owner Q5:** accept the cross-tab/reload behaviour change (refresh on load).

### S24 — Testing configuration cannot boot outside the test host (FIND-074)
- **Files:** startup guard in the existing security extension, `appsettings.Testing.json`.
- **Change:** refuse to start when the environment is `Testing`/`E2E` and the host is not the test host (marker set only by TestWebApplicationFactory and the e2e compose), or when the JWT key equals a known committed test key outside those hosts.
- **Bar:** boot-guard unit tests.

## Phase 5 validation per slice

Sonnet validator for each slice:
- Mutation proof of the new guard.
- Unit gate plus the slice's integration filter, run 3×.
- For UI-touching slices, a Playwright walk with S00 identities (never Checkout).
- Deploy follows automatically on a green push to main; verify through the CI run and the live app URL (BFG ssh unavailable).

## Code-derived (not provable without a live Stripe test-mode walk)
- Fixture payload shapes (S01).
- Webhook ordering and retries (S02–S04).
- Proration and refund amounts (S03, S10).
- Subscription Schedule transitions at renewal (S10).
- Customer Portal configuration (S09).
- FIND-102's GUID-lookup mechanism (S09). Its Phase 3 pin is behaviour-only: V5 mutation M6 stayed green, because with no Stripe seam the downstream call fails either way. S09 must first add a pin on S01's recorded customer id and see it go red.
- SQL Server translation of the S02 predicate, until a Database-category run in the test stack.

## Owner questions
1. The Enterprise plan advertises "Custom scrapers" (`SubscriptionPlanCatalog.cs:128-142`, `CanCreateScrapers=true`), but all scraper management UI is admin-only. **Recommend:** remove the promise and admin-gate scraper management (S15); tenant scrapers become a separate future feature.
2. Admin powers:
   - May an Admin grant Admin? **Recommend:** SuperAdmin only (S17).
   - May admins comp a paying customer? **Recommend:** no; refuse with 409 (S12).
   - Should admin user deletion be a soft delete (audited, reversible, sessions revoked) instead of today's hard delete? **Recommend:** soft delete (S20).
3. Billing product rules:
   - Annual discount amounts (S05).
   - Downgrades at period end, upgrades immediate with proration (S10).
4. Past-due grace length. **Recommend:** 7 days (S08).
5. Moving the refresh token to an HttpOnly cookie changes reload/tab behaviour (S23). Approve?
6. FIND-110: exclude exactly `POST /api/subscription/webhook` from cookie CSRF, with the Stripe signature as the mandatory authentication (S02). **Recommend:** approve. Stripe cannot send a double-submit pair, so no other fix lets a webhook through.

## Board mirror (`sailnexus`, assignee cc)
| Slice | Card | Finding cards (children) |
|---|---|---|
| S00 | t_2e6cb4b0 | — |
| S01 | t_4fc51bd2 | — (parent of S02–S07, S09, S10) |
| S02 | t_93653d82 | FIND-110 t_f023035b, FIND-095 t_77c51c2f, FIND-096 t_c4cb5306 |
| S03 | t_ae8c21b6 | FIND-083 t_c9595ad7 |
| S04 | t_5f2423c7 | FIND-106 (no card, P2) |
| S05 | t_9c2376e8 | FIND-082 t_abd81082 |
| S06 | t_910886b8 | FIND-104 t_6982321d |
| S07 | t_35770a50 | FIND-099 t_5a40c1b2 |
| S08 | t_859476bf | FIND-101 t_b601db72 |
| S09 | t_18c001ff | FIND-102 t_382b4518 |
| S10 | t_9cc01e1a | FIND-103 t_3bcf0fb0 |
| S11 | t_1a752d5e | FIND-100 t_91214ad6 |
| S12 | t_2666f28a | FIND-105 t_3c829475 |
| S13 | t_bc0364e8 | FIND-069 t_a7556bb7 |
| S14 | t_481360c2 | FIND-081 t_9d63cdf8 |
| S15 | t_52a4886e | FIND-001 t_30a30eab |
| S16 | t_0279dcec | FIND-002 t_445273f7 |
| S17 | t_d43a1798 | FIND-070 t_8e1cba16, FIND-088 t_4eb249c9 |
| S18 | t_52cb0bdc | FIND-097 t_84deb1a2 |
| S19 | t_3c0455df | FIND-078 t_11f665f7, FIND-079 t_c7df8bbd |
| S20 | t_782dab0e | FIND-080 t_7ff157cc |
| S21 | t_26b49f0a | FIND-087 t_30bc3e04 |
| S22 | t_0a760f45 | FIND-085 t_d9ca2914, FIND-086 t_949eabc0 |
| S23 | t_bf8e0001 | — |
| S24 | t_74d2ae06 | — |
