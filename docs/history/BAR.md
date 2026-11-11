# BAR — SailNexus elevation cycle 2 (targeted: auth/authz + billing)

HEAD f14e550e · 2026-09-13 · scope: flows F2 (account lifecycle) and F6 (billing) and every finding whose root cause is
authentication, authorization, session/token lifecycle or Stripe billing. Each item is falsifiable: it names the test
or observation that proves it. "HTTP test" = in-process `TestWebApplicationFactory` request through the real pipeline
(auth handler, policies, filters, CSRF middleware), never a controller instantiated with mocks. Every guard test carries
a mutation proof (break the guard → red → revert).

## X — cross-cutting bars (apply to every slice below)

- **X1 Authorization is declared, inventoried and locked.** A unit-gate test enumerates every controller action by
  reflection and computes its effective gate (class + method `[Authorize]`/`[AllowAnonymous]`/policy/roles/scheme). The
  result is compared to a checked-in allow-list (`Tests/Unit/Security/endpoint-authorization.approved.txt`). Adding an
  endpoint, or loosening one, fails the gate until the approved file changes in the same commit. Mutation: delete a
  `Roles =` from any admin action → red.
- **X2 Admin writes are role-gated at the attribute, not in the body.** No state-changing action that acts on platform
  data (not the caller's own rows) is reachable by a `User`-role principal: HTTP test returns **403** (not 404/200/500)
  for a User token and non-403 for Admin. Caller-less admin endpoints are deleted, not gated.
- **X3 Hubs expose no client-invokable broadcast.** No public hub method sends to `Clients.All`, another user's group, or
  an admin group. Server-originated broadcasts go through `IHubContext`/broadcasters only. A reflection test lists hub
  public methods against an approved list; a per-hub unit test with a fake `HubCallerContext` proves every join/subscribe
  method is caller-scoped (a User caller asking for `User_{other}` or an admin group is refused and never added).
- **X4 Revocation is total and immediate.** Every action that ends access (logout, sign-out-others, password change,
  self-delete, admin disable/lock/delete, role removal) makes **every** existing access token for that scope fail on the
  next request (401) and every refresh token fail refresh — including tokens issued *after* the caller's own. The acting
  session either continues with a freshly issued token that the SPA stores, or is signed out cleanly with one message.
  No 401 storm, no 429.
- **X5 One identity truth for "active".** Login (password, OAuth, dev-session), refresh, and token validation all consult
  the same active/locked/deleted state. A test per entry point proves a deactivated account is refused.
- **X6 Refusals are envelopes the SPA can render.** Auth/billing failures return `ApiResponse` with a stable `error.code`;
  the SPA shows exactly one message per failure (no stacked toasts) and never shows success for a failed operation.
- **X7 Money state has one writer and a simulator.** Every Stripe call goes through an injected `IStripeClient`; tests
  run against a fake Stripe HTTP handler with recorded fixtures, and webhooks are posted with a real
  `Stripe-Signature` computed from a test secret. No billing test touches the network. What stays unverifiable without
  a live test-mode account is listed per slice as **code-derived**.
- **X8 Characterize before change.** Each fix slice flips a pinned characterization test (the test diff shows the intended
  behavior change) and logs the change in CHANGES.md.

## F2 — authentication, session lifecycle

- **FIND-069 OAuth link cannot target another account.** `link-callback` ignores any query `userId`; the target account
  comes only from server-side, data-protected, single-use state minted by `link-challenge` for the authenticated caller
  and bound to the external-auth correlation. HTTP tests with a fake external scheme: (a) callback with a tampered
  `userId` links nothing and redirects with an error code; (b) a replayed state is refused; (c) a state minted for user A
  presented in B's browser links nothing; (d) the happy path links to A. The endpoint stays reachable only as the OAuth
  redirect target — no widened `AllowAnonymous`, no exemption.
- **FIND-081 OAuth sign-in honours MFA.** A user with `TwoFactorEnabled` or `TwoFactorRequired` signing in via OAuth gets
  the same MFA-pending challenge as password login, not tokens. Test: OAuth sign-in for an MFA user returns the pending
  token shape; completing MFA issues the session.
- **FIND-089 No auto-link to unconfirmed accounts.** Email-match linking happens only when the local account's email is
  confirmed; otherwise the user is told to sign in and link from settings. Test pins both branches.
- **FIND-078 The actor keeps their session.** Sign-out-others and change-password return a replacement token pair in the
  envelope; the SPA stores it; the next API call after the next access-token expiry succeeds. Vitest pins the store
  write; HTTP test pins the envelope; a walk (Free identity, two browser contexts) confirms the clicker stays signed in.
- **FIND-079 Sign-out-others evicts every other session.** Cutoff = now; the caller's replacement is issued after the
  cutoff. HTTP test: token issued to session B *after* A's token, A calls sign-out-others → B's token 401, A's new token
  200.
- **NEW-F2-13 Session-list revoke really revokes.** Revoking one session (by id) revokes that session's refresh token and
  its access token (jti) — and only for sessions the caller owns (404 for another user's id).
- **NEW-F2-12 Logout ends this device only.** Logout revokes the current refresh token and the current jti; other
  devices stay signed in. "Sign out everywhere" is the explicit sign-out-others action. Test: two sessions, logout on A,
  B still 200.
- **FIND-080 Deactivation ends access everywhere.** Self-delete, admin disable, admin lock: password login refused,
  OAuth refused, refresh refused (with `ACCOUNT_DISABLED`), existing access tokens 401, public voyage share links 404.
  One test per entry point.
- **FIND-087 One response parser.** The retry-after-refresh path and the normal path share one unwrap function; vitest
  proves a 401 → refresh → retry returns `data` (not the envelope) for `get`, `getPaged`, `post`.
- **FIND-071 / FIND-040 Tokens are not script-readable beyond need; CSRF exemption is a list.** The SPA no longer writes a
  JS-readable `auth_token` cookie; the backend no longer accepts a cookie token except where a top-level navigation
  requires it (the OAuth link challenge), which then carries CSRF-equivalent state. The CSRF exclusion lists only
  pre-authentication routes by exact path; a unit test enumerates `/api/auth/*` state-changing routes and fails if a
  cookie-authenticated one is exempt.
- **FIND-074 Security-off config cannot boot outside tests.** Starting with `ASPNETCORE_ENVIRONMENT=Testing` outside the
  test host fails at startup with a named error. Test: boot guard unit test.

## F2/F12 — role hierarchy

- **FIND-001 Admin writes need Admin.** Every scraper/learning/semantic admin write (incl. `learning/scrapers/{id}/optimize`,
  `analysis/{id}/cancel` ownership) is 403 for a User token, per X1/X2. Caller-less `ScraperPythonController` actions and
  unused `ScraperAdminController` actions are deleted after a caller check.
- **FIND-070 Moderators observe jobs, Admins operate them.** `trigger`, `retry`, `delete` are Admin/SuperAdmin; Moderator
  403. GET stays Moderator.
- **FIND-088 No privilege escalation.** Only SuperAdmin can grant/revoke SuperAdmin or Admin, or reset password / change
  email / lock / delete a SuperAdmin; an Admin attempting it gets 403 and an audit entry. An actor can never raise their
  own role. HTTP tests cover each verb.
- **FIND-085 Non-public listings are not public.** Pending/rejected user submissions are 404 to anonymous and to other
  users on detail and absent from every search/list endpoint; the owner and moderators can read them. Test covers detail
  + search.
- **FIND-086 Share snapshots carry no private text.** The public snapshot builds per-event-type public titles from
  structured fields; a payload test asserts no currency amounts, terms, or raw listing titles for every collector type.

## F6 — billing

- **B0 Stripe simulator exists (X7).** Fake Stripe HTTP handler + fixture JSON + signed-webhook helper, used by every
  billing test; one smoke test proves checkout create → `checkout.session.completed` webhook → entitled row, with no
  network.
- **FIND-083 One live subscription per user.** Creating checkout while an active/trialing/past_due Stripe subscription
  exists is refused (409 `SUBSCRIPTION_EXISTS`) and the UI routes to plan change. If a second
  `checkout.session.completed` still arrives (race, two tabs), the handler does not overwrite the live row: it cancels
  the newer subscription at Stripe (or the older, per rule stated in the slice) and records history; test proves exactly
  one billing subscription remains.
- **FIND-082 The interval you pick is the interval you pay.** The plan catalog carries monthly and annual Stripe prices;
  checkout takes `interval`; the session line item uses the matching price; the success/billing pages show the real
  interval from the row. Test: annual checkout → session created with the yearly price id.
- **NEW-F6-04 Success page tells the truth.** Verify-session reports `pending` (not 403) until the webhook lands and the
  page polls with backoff up to a bound, then shows "payment received, activating" with a retry; on upgrade it reports
  the new plan.
- **NEW-F6-05 A failed cancel never looks cancelled.** Failure shows one error and leaves the plan card unchanged; vitest
  pins it.
- **NEW-F6-07 Past-due is a visible, recoverable state.** `past_due` shows a banner with a working card-update path and
  keeps features for a stated grace window; enforcement test pins the grace rule.
- **NEW-F6-06 Card management works or is not offered.** Payment methods resolve the Stripe customer from the
  subscription row; card update uses Stripe-hosted UI (Customer Portal or SetupIntent + Elements); no raw card inputs
  are rendered (FIND-022 billing part).
- **NEW-F6-08 Downgrade does what the copy says.** Downgrade schedules the change for period end (subscription schedule
  or `cancel_at_period_end` to a lower price) and the copy shows the real effective date; Basic users can downgrade.
- **NEW-F6-12 / FIND-066 Admin grants are explicit.** A grant never rewrites a live Stripe row; it creates a distinct
  complimentary entitlement with no fake Stripe ids, writes an admin audit entry, and the user's billing page shows
  "complimentary" with Stripe actions hidden.
- **NEW-F6-19 Internal plans are not purchasable.** Checkout accepts only public paid plans; product init creates no $0
  or test prices in Stripe.
- **NEW-F6-15 Webhook sync is complete and idempotent.** `customer.subscription.updated` syncs `PlanId` from the price;
  handler work and the processed-event marker commit in one transaction; a replayed event is a no-op (test).
- **NEW-F6-01 Billing degrades, never 500s.** With Stripe unconfigured, `/plans` returns the catalog and billing actions
  return a typed `BILLING_UNAVAILABLE` envelope the UI renders.
