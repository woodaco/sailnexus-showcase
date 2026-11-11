# FLOWS — SailNexus elevation cycle 1 (Phase 1, stopped early)

Stack HEAD 2c494650. Phase 1 was ended by coordinator order before consolidation. This file is the orchestrator's
as-it-stands index, not the full consolidation the brief describes: every flow has a code trace, but only some flows
were walked in a browser. Per-flow detail (journeys, state matrices, walk scripts, screenshots) lives in the local
working files `.elevation/flows/F<n>-trace.md`, `F<n>-walk.md` and `shots/F<n>/` (not committed). Gaps verified by
the orchestrator are promoted into `FINDINGS.md` (Phase 1 addendum, FIND-077…093).

## Audit status

**Walked** means a Sonnet headless Playwright walk reproduced behavior in the browser. **Code-derived** means an Opus
trace read the code and nothing ran. Flows F5–F9, F11 and F12 are **NOT AUDITED in the browser**: their claims are
code-derived only.

| Flow | Journeys | Trace gaps (NEW) | Walk | Worst verified gap |
|---|---|---|---|---|
| F1 Visitor & marketing | 9 | 18 (+2 from walk) | walked, all 9 journeys | FIND-084 anonymous browse dead-ends (P1, walked) |
| F2 Account lifecycle | 10 | 19 (+5 from walk) | walked, 10 journeys; OAuth + admin steps not observable | FIND-080 deactivated accounts keep access (P1, walked) |
| F3 Search & browse | 9 | 27 (+2 from walk) | anonymous surfaces only; all /app journeys not observable (registration rate limit) | FIND-090 unbounded page size, page=0 → 500 (P2, walked) |
| F4 Watch, alerts, notifications | 7 | 28 (+1 from walk) | partial, Free user: J1 alerts, J2 favorites, J3 notifications, J5 gate walked; J4 (beyond push check), J6 dashboard, J7 realtime not walked | FIND-003 push opt-in 404s (P1, walked) |
| F5 Market intelligence | 5 | 23 | not walked | FIND-006 widened: every deals sort renders the same order (P1, code) |
| F6 Billing & subscription | 8 | 19 | not walked | FIND-083 second checkout orphans a paid Stripe subscription (P1, code) |
| F7 Community contributions | 6 | 18 | not walked | FIND-085 pending/rejected user listings publicly readable (P1, code) |
| F8 Atlas knowledge base | 8 | 19 | not walked | FIND-092 unsanitised {@html} in Bosun chat (P2, code) |
| F9 Voyage timeline | 4 | 12 | not walked | FIND-086 public share snapshot leaks financing estimates (P1, code) |
| F10 Admin: scraping operations | 12 | 23 (+1 from walk) | non-admin probes only; all 12 admin journeys not observable (no admin credentials) | FIND-001 confirmed in browser (P0, walked) |
| F11 Admin: learning, clustering, LLM, config | 12 | 20 | not walked | FIND-001 widened to learning optimize (P0, code) |
| F12 Admin: users, money, audit | 14 | 29 | not walked | FIND-088 Admin can grant SuperAdmin (P1, code) |

## Flows that do not complete end to end (verified)
- **F1/F3 anonymous browse**: page 2 never loads; every listing card sends anonymous visitors to /login; "Browse Models"
  loops back; sign-up CTAs on listing detail crash (FIND-084, walked).
- **F2 security settings**: "Sign out other sessions" and "Change password" sign the user out of their own session
  (FIND-078, walked).
- **F6 checkout**: annual plans are billed monthly; a second checkout creates a second live subscription (FIND-082,
  FIND-083, code).
- **F10 per-run cancel**: the cancel never reaches Python (FIND-077, code).

## Trace claims refuted or downgraded by walk or orchestrator
| Claim | Outcome |
|---|---|
| NEW-F1-06 Back from a listing loses filters | refuted by walk (filters survive); page has two search inputs, one always empty (P3) |
| NEW-F1-07 offline search shows "No Boats Found" | partial: failure is never surfaced; with earlier results the page silently shows stale data |
| NEW-F1-15 public atlas XSS | downgraded to P2 hygiene (FIND-092): bodies are seed-only today |
| NEW-F2-04 OAuth auto-link takeover (P1) | downgraded to P2 (FIND-089): production requires confirmed email for password sign-in |
| NEW-W-F2-04 stack trace leak (P2) | downgraded to P3: stack traces are Development-only (`Infrastructure/GlobalExceptionMiddleware.cs:102,184-206`) |
| NEW-F5-15 analytics without Pro gate (P1) | ranked P2 (FIND-091): local-fleet LLM cost, product intent unconfirmed |
| NEW-F4-08 Free user at the 5-favorite cap gets a 500 | refuted by walk: no 500 — the cap is not enforced at all (6th and 7th favorite accepted, header "7/5") → FIND-094 |
| NEW-F4-21 Free user sees "set preferences" with no upgrade path | refuted by walk: an explicit "Pro Plan Required / Upgrade to Pro" gate renders |
| NEW-F4-10 failed favorite delete reports success | revised by walk: an error toast shows, but the row still disappears until reload |
| NEW-W1-19 listing cards link to /app (walker P0) | ranked P1 inside FIND-084: dead end, no data or security impact |

## Walk coverage gaps
- **No admin session.** Walkers are blocked from reading the seeded admin password (sandbox credential policy), and the
  dev-session endpoint returns 404 from the host (loopback check sees the Docker gateway). Every admin journey in
  F7, F10, F11 and F12 is code-derived.
- **Registration rate limit.** `[RegisterRateLimit]` allows 3 registrations per hour per IP
  (`Filters/AuthRateLimitAttribute.cs:267-270`). Once earlier walks used them, the F3 walk could not sign in.
- **No payment or email simulation.** No Stripe CLI, webhook fixture route or email sink exists, so billing and
  notification delivery stay code-derived.
- **Not walked at all:** F5, F6, F7, F8, F9, F11, F12. F4 partial.

## Unverified P1 suspicions (code-derived, carry to targeted sweeps)
NEW-F7-01 buyers cannot see seller contact · NEW-F6-01 subscription API 500s without a Stripe key · NEW-F6-04 checkout
success races the webhook · NEW-F6-05 failed cancel shown as success · NEW-F6-07 failed renewal silently drops to Free ·
NEW-F5-06 stale plan after MFA login or upgrade.
