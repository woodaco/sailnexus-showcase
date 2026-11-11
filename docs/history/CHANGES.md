# CHANGES — elevation cycle 2 slice log

One entry per REFACTOR_PLAN.md slice as it lands on main.

## S20 — One active-account truth across every sign-in path (FIND-080)

- New `IAccountAccessPolicy` (`Services/Users/AccountAccessPolicy.cs`): the
  `ApplicationUser` row (`IsActive`, `IsDeleted`, Identity lockout) is the one
  account-state truth. `CanSignInAsync` is asked by password login, OAuth
  sign-in and the controller re-decision (through `ISignInPolicy`, which now
  also reports `AccountLocked`), MFA completion, dev-session, refresh and
  `OnTokenValidated` (by id, cached 60 s per process, dropped on every change
  this process makes). A lockout blocks new sessions only. `AuthTokenIssuer`
  refuses to mint for a disabled or deleted account as a backstop.
- Self-delete deactivates the `ApplicationUser` (it used to flip only the
  domain `User.IsActive`, which nothing reads, so the password still signed in)
  and ends every session. The domain flag is kept as a display mirror.
- Admin lock, admin disable through `PUT /api/user/{id}`, admin delete and bulk
  delete end every session (`RevokeAccessAsync`: rows, families, `sid`s, a
  cutoff one second before now for `sid`-less tokens). `DELETE /api/user/{id}`
  and `POST /api/user/bulk/delete` now call the audited
  `IUserAdminService.SoftDeleteUserAsync` (owner Q2); the hard-delete code is
  gone, and so is the unused user-wide `IUserManager.RevokeRefreshTokenAsync`.
  Unlock / re-enable drops the cached state.
- Refresh refuses an inactive account with `ACCOUNT_DISABLED` and revokes the
  session it just rotated. Public voyage share links of an inactive owner are
  404.
- Tests: the four FIND-080 pins in `SessionLifecycleCharacterizationTests` flip
  to `FIXED_*` (self-delete refuses the password and kills every device's
  tokens; admin soft delete and admin lock make the live access token 401 and
  refresh fail; the share link is 404). `AccountAccessTests` adds one test per
  remaining entry point (state-only 401 and `ACCOUNT_DISABLED` refresh with no
  revocation, admin delete and bulk delete are audited soft deletes, disable
  through update, unlock with a cached disabled state, OAuth for a locked and a
  disabled account, MFA completion after a disable). Unit tests cover the
  policy table, the by-id cache and invalidation, the sign-in policy, the
  issuer backstop, login lockout and soft-delete, refresh, and dev-session.
  With the rule forced to "allowed" 26 of them fail; with `RevokeAccessAsync`
  a no-op 7 fail.
- The endpoint-authorization snapshot is unchanged: no route or policy moved.

## S19 — Sign-out-others and change-password keep the actor signed in (FIND-078, FIND-079)

- Sign-out-others (`POST /api/auth/revoke-other-sessions`, and the session
  list's `DELETE /api/auth/sessions`) now go through one
  `IAuthSessionTrackingService.RevokeOtherSessionsAsync`: every session but
  the caller's `sid` ends (row, refresh family, `sid`), plus any live refresh
  family of the user with no row (`IRefreshTokenStore.GetActiveFamilyIdsAsync`).
  A token another device minted AFTER the caller's is 401 too, by its
  revoked `sid` (FIND-079). The `iat - 1` per-user cutoff stays as well
  (fix round 1): only it reaches a `sid`-less pre-S18 access token, and a
  `sid`-less caller with no linked row sweeps the refresh families whose
  live token predates that cutoff (`GetActiveFamilyIdsAsync(issuedAtOrBefore)`). The caller's refresh family is no longer
  revoked and no replacement refresh token is returned (FIND-078: the SPA
  ignored it and the next refresh failed with `INVALID_TOKEN`).
- Change-password (`UserManager.ChangePasswordAsync`) ends every session
  (`RevokeAllSessionsAsync`), starts the caller a new one through
  `IAuthTokenIssuer` (remember-me when the caller's token outlived the
  standard access-token lifetime) and returns `SessionTokensDto`. The
  per-user cutoff for `sid`-less tokens sits one second before the current
  second; the old cutoff = now rejected the caller's own next request (the
  401 storm and 429 refresh of FIND-078).
- SPA: `authStore.applySessionTokens` is the one token write (state, API
  bearer, stored pair, refresh timer); the refresh path uses it and
  `profileStore.changePassword` stores the returned pair through it.
- Tests: the FIND-078/079 pins in `SessionLifecycleCharacterizationTests`
  flip to `FIXED_*` (caller's refresh still rotates after sign-out-others;
  change-password returns a working pair and kills the old session and other
  devices; sessions issued before and after the caller, including a token
  minted by refreshing, are 401; a session with no row is reached). Unit
  tests cover the manager's revoke-then-issue order, the cutoff second and
  remember-me; vitest covers the store write. With the old controller, or
  the old cutoff = now, the new tests fail. Fix round 1 adds three: a
  `sid`-less access token on another device is 401 after sign-out-others and
  after `DELETE /api/auth/sessions`, and a `sid`-less caller ends an older
  legacy session while keeping its own (all three fail on the round-0 code).
- The endpoint-authorization snapshot is unchanged: no route or policy moved.

## S18 — Per-device sessions: logout and session revoke are real (FIND-098, FIND-097)

- A sign-in is one session. `AuthTokenIssuer` (every sign-in path) mints the
  refresh family first; its id is the session id. The access token carries it
  as the `sid` claim and the new `UserSessions.RefreshTokenFamilyId` column
  (migration `S18UserSessionRefreshFamily`, plus an index on user + family)
  links the device-list row to it. The issuer now writes that row and the
  `sn_session_id` cookie for every path (MFA and OAuth sign-ins used to get a
  row only on their first refresh). Refresh keeps the family, so refreshed
  access tokens keep the `sid`, and touches the family's row (a pre-S18 family
  gets a row on its next refresh).
- `OnTokenValidated` rejects a revoked `sid`: a Redis entry per session with a
  TTL of the longest access-token lifetime plus clock skew. It replaces the
  per-`jti` blacklist, which had no caller. The per-user `iat` cutoff stays
  (password change, refresh reuse, sign-out-others until S19).
- Logout (FIND-098) ends the caller's session only: its family, its `sid` and
  its row. The user-wide `RevokeRefreshTokenAsync(userId)` call (all refresh
  tokens plus a cutoff = now, which signed out every device) is gone from
  logout. A token with no `sid` revokes nothing server-side.
- Session revoke (FIND-097): `DELETE /api/auth/sessions/{id}` revokes that
  row's family and `sid`, so the device's access token is 401 and its refresh
  fails. Before, only `IsActive` flipped and both tokens kept working. Another
  user's id is now HTTP 404 (was 200 with a `NOT_FOUND` body, X6).
  `DELETE /api/auth/sessions` revokes every other row the same way. The list
  marks the caller's row by `sid`, falling back to the cookie.
- Pre-S18 rows have no family; revoking one can only flip the row.
- Tests: the W1 pins in `SessionLifecycleCharacterizationTests` flip to
  `FIXED_*` (logout on A leaves B at 200 and kills A's access and refresh;
  logout after a refresh kills the refreshed token; revoke by id gives 401 and
  a failed refresh; another user's id gives 404; revoke-all; the current-row
  marker by `sid`). The logout unit tests verify only `EndSessionAsync` runs
  and the user-wide path never does. The jti round-trip tests become sid
  round-trip tests. With the behaviour reverted (no sid check, user-wide
  logout, 200 for a foreign id, no family revoke) and the tests kept, the new
  tests fail.
- The endpoint-authorization snapshot is unchanged: no route or policy moved.

## S22 — Private listings and share snapshot text stay private (FIND-085, FIND-086)

- One visibility specification, `Services/Listings/ListingVisibility`:
  Approved listings are public; a Pending or Rejected user submission is
  visible only to its submitter and to moderators (Admin, SuperAdmin,
  Moderator). `GET /api/listings/{id}` and `GET /api/listings/details/{id}`
  resolve the caller (`IListingViewerResolver`, read-only: role claims plus
  the domain `Users` row of the token subject) and answer 404 for a hidden
  listing, the same answer as an unknown id. The detail read used to fetch
  by id with no `SubmissionStatus` check, so any submission (seller contact
  fields included) was readable anonymously by sequential id.
- Every list and search surface applies the specification with the
  anonymous viewer, so the public catalogue is the same for every caller:
  `GET /api/listings` (and everything built on it: saved-search runs,
  market search, `/api/boats/{id}` search, hybrid SQL results), search
  suggestions, export, filter options, top deals, nearby, similar (a
  non-public source listing has an empty list), listings by boat model,
  compare (a non-public id is treated like an unknown one, 400), the
  recommendation candidates, and semantic hybrid hits (the vector index
  is not trusted for visibility). Owners still see their submissions in
  `/app/my-submissions`; moderators in the moderation queue.
- The public voyage snapshot no longer copies collector free text. Event
  titles come from a per-event-type phrase map
  (`VoyageSnapshotPublicText`), the subtitle is at most the neutral
  "{Year} {Make} {Model}" label, and stage/commendation names are looked up
  by code in the summary's catalogues. It used to publish, for example,
  "Provisioning requested for <listing title>" and
  "$<monthly>/mo estimate · <n>yr term". Top boats use the neutral label
  too; they used to carry the scraped listing title.
- Not changed: `GET /api/listings/{id}/price-history` still answers by id
  (prices only, no listing fields).
- Tests: `ListingVisibilityTests` (HTTP, real tokens: detail and details
  modal for anonymous / other user / owner / moderator / admin across
  Pending, Rejected and Approved; search lists only approved rows for every
  caller with a public-only total; suggestions, compare, similar), unit
  tests for the specification (expression and in-memory forms agree) and a
  payload test that runs once per `JourneyEventType` with hostile collector
  text and asserts no currency, terms, listing title, search text or marina
  name reaches the payload. The FIND-085 and FIND-086 characterization pins
  flip to FIXED. With the specification mutated to allow everything and the
  snapshot copying collector text again, 56 of these tests fail.

## S15 — Admin writes and admin reads require Admin (FIND-001)

- `ScraperManagementController`, `ScraperAdminController`,
  `ScraperPythonController` and `SemanticIntelligenceLearningController` are
  class-gated `[Authorize(Roles = AdminOrSuperAdmin)]`. They used to carry a
  bare `[Authorize]` and there is no fallback policy, so any signed-in user
  could edit, delete or bulk-delete every scraper configuration, stop or
  pause all Python workers, and read rule definitions, learning statistics
  and scraper profiles. All their SPA callers live under `/admin`.
- The Python service still reaches the learning surface: it authenticates
  with `X-API-Key`, whose principal carries the Admin role, so it passes the
  class gate (pinned by an integration test). The now-redundant method-level
  role attributes on those two controllers are removed. The Python client's
  other calls into `/api/scrapers` (`get_scraper_config`, unused; `seed-urls`,
  a route that does not exist, degrading to an empty list; the deep health
  probe, which counts any status under 500 as reachable) never authenticated
  there — those controllers use the JWT default scheme — so ingestion is
  unchanged.
- Semantic admin reads `configuration`, `validate-setup`,
  `optimization/status` and `analysis/{id}/progress` require Admin.
  `POST analysis/{id}/cancel` had no caller anywhere and is deleted.
- Deviation from the plan: `GET readiness` stays authenticated-only, because
  `/app/market-map` reads its listing count as a plain user; it exposes only
  aggregate counts and a connected flag.
- `market-stats`, `filter-options` and `top-deals` carry an explicit
  `[AllowAnonymous]` (no behaviour change). The endpoint inventory now has
  zero `NONE` rows, and a unit test keeps it that way.
- Owner Q1 (Enterprise "Custom scrapers") is still open: the catalog copy and
  the `RequireSubscriptionFeature(CreateScraper)` attributes are left as they
  are. With the admin gate they no longer change who can create a scraper
  (admins skip subscription gates).
- Tests: `AdminSurfaceAuthorizationTests` (reflection: exact Admin+SuperAdmin
  class gate, no anonymous action, the semantic admin reads, public reads
  explicit, no un-annotated endpoint); the FIND-001 characterization pins
  flip to FIXED as a theory over 29 endpoints (User 403, Admin passes), plus
  the cancel deletion, the Python API-key path and the readiness and public
  read contrasts. With the old controllers, 44 of the 95 S15-related security
  tests fail (including the approved inventory).

## S13 — OAuth link state is server-side and single-use (FIND-069)

- `link-callback` no longer takes the account to link from `?userId=`. It
  used to be anonymous and trust that query value whenever the request had no
  bearer token (a provider redirect never does), so anyone who knew a user id
  could attach their own Google login to that account and sign in as it.
- `link-challenge` mints a state `{userId, provider}` through the new
  `IOAuthLinkStateStore` (Redis, data-protected, keyed by the nonce hash,
  10-minute TTL, single use via an atomic claim). The nonce travels in the
  protected `AuthenticationProperties.Items`; a browser binding in the
  HttpOnly `sn_oauth_link` cookie. The callback consumes the state once and
  requires the same provider, the same browser, and — if the caller is still
  signed in — the same user. Every presentation burns the state.
- `LinkToExistingUserAsync(userId, …)` is replaced by
  `LinkFromConsumedStateAsync(OAuthLinkState, …)`; only the store constructs
  an `OAuthLinkState`, so no caller can link by raw user id.
- Tests: `OAuthLinkStateTests` (HTTP, fake Google scheme that protects its
  state like the real handler): tampered `userId` links nothing, a replayed
  state is refused, A's state in B's browser (or with B's bearer) links
  nothing, the happy path links to A, plus store tests for expiry, provider
  mismatch, moved values, hashing and a concurrent-redeem race. The FIND-069
  characterization pin flips to FIXED.

## S12 — Admin grants are explicit and audited (FIND-105, absorbs FIND-066)

- The admin plan endpoint never rewrites a `Source = stripe` row: a user
  with a live paid subscription gets 409 `STRIPE_SUBSCRIPTION_ACTIVE` with
  guidance (manage it at Stripe first). It used to overwrite the paid row's
  `PlanId` while Stripe kept billing the old price.
- Grants carry null Stripe ids. `UserSubscription.StripeSubscriptionId`,
  `StripeCustomerId` and `StripePriceId` are nullable (migration
  `AdminGrantNullableStripeIds`: columns nullable, the unique subscription-id
  index filtered to non-null, existing synthetic `admin_…`/`price_…` ids on
  grant rows cleared).
- Grant, change, revocation (`free` ends the live grant) and refusal are
  recorded through `IAdminAuditWriter`. Unknown plan ids are 400.
- `/api/subscription/status` carries `complimentary`; the billing page shows
  "Complimentary" and hides change plan, cancel and payment methods. The
  update/cancel endpoints answer 409 `COMPLIMENTARY_PLAN` for a grant instead
  of calling Stripe with an id that does not exist there. The admin user list
  marks complimentary rows and explains the paid-subscription refusal.

## S04 — Webhook sync is complete and atomic (FIND-106)

- Review fixes: webhook success counters (`subscription_plan_synced_from_webhook`,
  `subscription_update_unknown_price`, `checkout_completed` and friends,
  `subscription_payments_*`, `subscription_trial_will_end`,
  `checkout_duplicate_subscription_canceled`) are queued with
  `AmbientTransaction.AfterCommitAsync` and recorded only after the webhook
  transaction commits — dropped on rollback, savepoint rollback or an
  execution-strategy retry, so a failed or redelivered event is never
  double-counted. An unknown price no longer overwrites the row's
  `StripePriceId`/amount/interval, so the same-price short-circuit can never
  silence it: every later event on that price re-resolves and reports it
  again. `PlanIdFromMetadata` / `GetPlanFeatures` doc comments untangled.

- `StripeWebhookProcessor` (new, behind `IStripeWebhookProcessor`) owns the
  verified-event pipeline the controller used to inline. The
  `ProcessedStripeEvents` marker is inserted first and commits in one
  transaction with the handler's writes; its key on the event id is the
  replay guard (a concurrent duplicate fails the insert and is acknowledged
  as a duplicate instead of running the handler a second time). A handler
  failure commits nothing — previously the handler committed on its own and
  the marker could be missing, so the redelivery duplicated history.
- `Infrastructure/AmbientTransaction`: handlers and the checkout recorder
  join an open transaction under a savepoint (the recorder's "not recorded"
  path rolls back only its own work) and own one otherwise, so direct
  service calls behave as before.
- `customer.subscription.updated` syncs `PlanId` (plus amount, currency,
  interval) from the new price via catalog `plan_id` metadata on the price,
  the expanded product, or Stripe (`ResolvePlanIdForPriceAsync`). An unknown
  price logs an error, bumps `subscription_update_unknown_price` and keeps
  `PlanId`. Plan/status changes write one `subscription_updated` history row.
- Subscription caches are invalidated after the webhook commit, not inside it.
- Tests: `WebhookSyncAtomicTests` (SQLite, real transactions and
  savepoints): replayed plan change writes one history row; dashboard price
  without metadata resolves through its product; unknown price keeps the
  plan; a handler failing after its writes commits nothing and its
  redelivery writes once; a concurrent delivery committing the marker first
  is a duplicate with no handler call; AmbientTransaction nested/owned
  semantics. Characterization pins FIND-106 flipped to FIXED. The SQLite
  test context gives rowversion columns a default.

## S03 — One live subscription per user (FIND-083)

- Checkout guard: `CreateCheckoutSessionAsync` refuses a user who already
  has a live Stripe subscription with `SubscriptionExistsException`, which
  the controller maps to `409 SUBSCRIPTION_EXISTS` carrying
  `{currentPlanId, currentStatus, requestedPlanId}` in `error.details`.
  Each local live Stripe row is verified at Stripe first; a row Stripe
  reports ended or missing (a missed `subscription.deleted`) is closed with
  a `stale_subscription_closed` history row instead of locking the user
  out. Admin grants never block checkout (S02 supersedes them).
- Race backstop: when a second checkout completes for a user whose recorded
  subscription is still live at Stripe, the recorded one is kept and the
  new one is cancelled at Stripe with proration and an immediate invoice,
  a `duplicate_subscription_canceled` history row is written, and the user
  gets an in-app notice pointing at Change Plan. Webhook redelivery is
  idempotent. The recording runs in a transaction under a per-user
  `sp_getapplock` and re-checks for a live row under the lock. The S02
  rebind of a live row to a different Stripe id is gone.
- `SubscriptionCheckoutRecorder` holds the recording/duplicate half, so
  `SubscriptionCheckoutService` stays under the 800-line cap.
- Frontend: the store reports `SUBSCRIPTION_EXISTS` without a toast;
  `/pricing` and `/checkout` route an existing subscriber to
  `/app/billing?change_plan=<id>`, and the billing page's upgrade goes
  through a new `UpgradeDialog` and `PUT /api/subscription/update` instead
  of a second Checkout. `apiService` exposes the envelope's `error.details`.
- Tests: `OneLiveSubscriptionPerUserTests` (refusal per live status, stale
  closure, grants and other users, the 409 envelope, the two-session race,
  redelivery, already-cancelled duplicate, Stripe errors retried); the
  simulator gained subscription DELETE and status control; the FIND-083
  characterization pin is flipped to FIXED; frontend store, pricing,
  checkout and billing plan-change tests.

## S02 — Checkout-completed resolves the right subscription row (FIND-095, FIND-096)

- `UserSubscriptionQueries` is the one translatable definition of "which
  row counts": `ActiveSubscriptions()` (active/trialing, period not ended)
  and `LiveSubscriptions()` (active/trialing/past_due/unpaid, `EndedAt`
  null). `UserSubscription.IsActive` is `[NotMapped]` and delegates to the
  same rule.
- FIND-095: `HandleCheckoutSessionCompletedAsync` no longer queries the
  unmapped `IsActive` (EF threw before recording the paid checkout). It
  resolves by `StripeSubscriptionId` (Stripe rows only), then the user's
  live Stripe row (a rebind of a different Stripe id logs a warning,
  counts `checkout_completed_rebound_live_row`; S03 replaced the rebind
  with duplicate resolution), else a new `Source = stripe` row. It also
  records `AmountCents`, trial fields and `CancelAtPeriodEnd`, and the
  history row now carries the real `UserSubscriptionId` FK (it was 0).
- FIND-096: a live admin grant is ended (`canceled`, `EndedAt`, history
  `admin_grant_superseded`, metric `admin_grant_superseded_by_checkout`),
  never overwritten, so renewal/cancel/payment-failed webhooks reach the
  paid Stripe row instead of skipping an `admin_grant` row.
- Readers moved onto `ActiveSubscriptions()`: enforcement limits/features,
  lifecycle get/update/cancel, upcoming billing, the usage tracker and the
  admin stats. Behaviour change: a running Stripe trial now gets its plan's
  limits (enforcement was active-only while `IsActive` counted trials), and
  a row whose period has ended no longer reads as the current subscription.
- Pins flipped: the S01 smoke now ends in one entitled Stripe row;
  `BillingCharacterizationTests` FIND-095 pins are now FIXED tests
  (in-memory handler + SQL Server `ToQueryString`).
- Not in this slice: FIND-110 (the webhook CSRF exclusion, owner Q6) has
  its own card, so the smoke still calls the handler rather than HTTP.
- Review follow-up (grant then checkout leaves two rows): billing history,
  invoice-download ownership and Stripe-customer reuse resolve through
  `StripeCustomerRows()` (Source = stripe, newest first) instead of the
  user's first row, which was the ended grant's `admin_…` customer (empty
  history, refused own invoice, a duplicate customer per checkout). Invoice
  ownership reads `Invoice.CustomerId` (the unexpanded `Customer` was null).
  The admin grant endpoint edits only a live row, else creates a new
  grant, so it never reactivates an ended grant. The profile DTO and the
  admin user list use `ActiveSubscriptions()` (a Stripe trial shows its
  plan; an ended period shows Free).
- Second review follow-up: upcoming billing asks Stripe only when the
  entitled row is `Source = stripe`; a grant-only user gets the grant's
  period and amount instead of a resource_missing error for `admin_…`.
  The admin grant endpoint renews an admin grant whose period has run out
  (a fresh month) and, for a live Stripe row past its period, creates a
  new grant instead of editing Stripe's row, so a 200 always leaves the
  user entitled.
- Third review follow-up (supersedes the second's "grant beside a live
  Stripe row past its period"): the admin plan endpoint refuses with 409
  `STRIPE_SUBSCRIPTION_ACTIVE` for ANY live Stripe row (active, past_due,
  unpaid, not ended), since a renewal webhook that is merely late would
  otherwise leave two entitled rows with the grant winning every reader.
  Pairs written before this are healed: `customer.subscription.updated`
  and `invoice.payment_succeeded` that leave the Stripe row entitled end
  every live grant of the user with an `admin_grant_superseded` history
  entry (one shared helper, `AdminGrantSupersession`, also used by
  checkout-completed). `GetUserSubscriptionAsync` syncs with Stripe only
  for a `Source = stripe` row, so a legacy `admin_…` grant is never looked
  up. The lifecycle row picks break `CreatedAt` ties by `Id`, and plan
  change and cancel call Stripe with the id of the row they change. The
  endpoint edits no Stripe-owned field (plan, status, period) of a Stripe
  row. Tests in `GrantThenCheckoutReadersTests` run the real lifecycle
  service against the simulator: grant refused over an expired live row,
  a renewal webhook leaves the Stripe row the only entitled row and update
  and cancel reach its `sub_` id, a paid invoice ends a leftover grant, a
  grant-only user (including legacy `admin_` ids) sends Stripe no request
  at all, and a `CreatedAt` tie resolves to the same row in every reader.
- Fourth review follow-up: entitlement enforcement
  (`SubscriptionEnforcementService.GetPlanFeaturesAsync` / `GetLimitsAsync`)
  now picks its row with `NewestFirst()` as well, so a `CreatedAt` tie gives
  the same row there as in the lifecycle and billing readers (the checkout
  recorder, the checkout-status poll, checkout's live-row scan and the
  profile DTO use it too). `free` on the admin plan endpoint ends every live
  grant even beside a live Stripe row (untouched), so a grant left next to
  a Stripe row that no renewal will end (unpaid, or past_due beyond grace)
  can still be removed; any other change beside a Stripe row stays 409.
  Tests: the tie test now covers enforcement; free beside an unpaid or
  lapsed past_due Stripe row ends the grant and leaves the Stripe row
  as it was; free beside a Stripe row with no grant is still 409.
- The S02 bar is only partly met until the FIND-110 card lands: the SQL
  translation check is a SQL Server `ToQueryString` unit test rather than a
  Database-category test, and the S01 smoke still bypasses HTTP.

## S01 — Stripe simulator seam (B0, X7)

- One singleton `IStripeClient` (`AddStripeClient()`, built by
  `StripeClientFactory` from the configured key over Stripe.net's pooled
  `SystemNetHttpClient`) plus a singleton `StripeApiSettings` that resolves
  the secret key once (env-specific → `Stripe:SecretKey` →
  `STRIPE_SECRET_KEY`), the publishable key and the webhook secret.
- `SubscriptionStripeContext`, `PaymentService` and `AdminPaymentsController`
  build every Stripe.net service as `new XService(stripeClient)`. The
  process-global `StripeConfiguration.ApiKey` writes are gone; before, two
  scoped constructors each wrote their own (differently resolved) key into
  it, so the key in use depended on construction order.
- `AdminPaymentsController` takes the client and settings from DI (it used
  to inject `IPaymentService` only for its constructor side effect).
  `SubscriptionController` reads the webhook secret from `StripeApiSettings`.
- Behaviour note: `SubscriptionStripeContext` now uses the same key
  precedence as `PaymentService` (it used `SecretKey ?? TestSecretKey ??
  LiveSecretKey`); with the deployed single `Stripe:SecretKey` both agree.
- Test seam (`Tests/Unit/Billing/Stripe/`): `FakeStripeHandler`,
  `StripeFixtures` + `fixtures/*.json`, `StripeWebhookSigner`,
  `StripeSimulator`, and the `UseStripeSimulator` factory hook.
- Pins: the smoke test runs create checkout → signed
  `checkout.session.completed` → handler with no network and pins today's
  FIND-095 failure at the row lookup (S02 flips it to the entitled row and
  moves it onto HTTP). `StripeSeamScanTests` (reflection over every
  Stripe.net service + source scan) fails on any `new XService()` without a
  client or any use of the global key/client.
- Code-derived: fixture shapes follow the Stripe.net 47.3.0 models and the
  API reference, not recorded traffic.
