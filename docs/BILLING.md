# Billing & Subscriptions

SailNexus monetizes via four-tier Stripe subscriptions, with feature
gating enforced both server-side (controller / service) and
client-side (SPA). One canonical entity (`UserSubscription`), one
webhook endpoint, one enforcement service, one Hangfire reaper.

For Pro+ vs admin auth attributes, see
[AUTH_SECURITY.md](./AUTH_SECURITY.md#roles-policies-tier-gating).

## Plans

`SubscriptionPlanId` enum + `SubscriptionEnforcementService.PlanFeaturesConfig`:

| Plan | Favorites | Alerts | Saved searches | AI | SMS | Export | Scrapers | API |
|---|---|---|---|---|---|---|---|---|
| **Free** (0) | 5 | 3 | 1 | — | — | — | — | — |
| **Basic** (1) | ∞ | 10 | 5 | — | — | CSV | — | — |
| **Pro** (2) | ∞ | ∞ | ∞ | ✓ | ✓ | CSV + PDF | — | — |
| **Enterprise** (3) | ∞ | ∞ | ∞ | ✓ | ✓ | CSV + PDF | ✓ | ✓ |

`Admin` / `SuperAdmin` roles bypass all limits — every flag is true,
regardless of subscription. "Pro+" in the UI means **"can use AI
features"** = `Pro | Enterprise | Admin | SuperAdmin`.

Predefined plans (Stripe products + prices) are initialized from
`Services/Users/Subscriptions/PredefinedPlans.cs` on startup —
idempotent upsert against the live Stripe API.

## Entities

### `UserSubscription` (`Models/Subscription/UserSubscription.cs`)

| Field | Notes |
|---|---|
| `Id`, `UserId`, `AspNetUserId` | Identity links |
| `StripeSubscriptionId`, `StripeCustomerId`, `StripePriceId` | Stripe correlation |
| `PlanId` | `SubscriptionPlanId` enum |
| `Status` | `active | trialing | past_due | canceled | incomplete | incomplete_expired | unpaid` |
| `CurrentPeriodStart`, `CurrentPeriodEnd`, `TrialStart`, `TrialEnd` | Stripe-mirrored windows |
| `CancelAtPeriodEnd` | bool — soft cancellation |
| `Amount` (decimal), `AmountCents` (long), `Currency` (`USD`), `Interval` (`month | year`), `IntervalCount` | Billing |
| `Metadata`, `UsageData`, `PlanFeatures` | All JSON columns |
| `CreatedAt`, `UpdatedAt`, `LastPaymentAt`, `CanceledAt`, `EndedAt` | Audit |
| `PendingPlanId`, `PendingInterval`, `PendingChangeAt`, `PendingScheduleId` | S10: a downgrade waiting for the period end — the plan and interval it moves to, when (the current `CurrentPeriodEnd`), and the Stripe Subscription Schedule carrying it. Null when nothing is pending; `ClearPendingChange()` forgets it |
| `PastDueGraceEndsAt` | S08: while `past_due`, the plan is kept until this instant (first failure + grace); kept while `unpaid`, cleared on recovery or end. Set only through `ApplyStatus` |
| Computed | `IsActive`, `IsInTrial`, `DaysUntilNextBilling` |

**Which row counts (S02).** `IsActive` is computed and unmapped, so it can
never appear in an EF query (FIND-095). Every reader goes through
`UserSubscriptionQueries` (`Models/Subscription/UserSubscriptionQueries.cs`):

- `ActiveSubscriptions()` — entitled now: `Status` in `active | trialing`
  and `CurrentPeriodEnd > now`, **or** (S08, FIND-101) `Status = past_due`
  and `PastDueGraceEndsAt > now`. `IsActive` delegates to the same rule
  (`IsEntitled`), and a unit test keeps the two in step.
- `PaymentOwedSubscriptions()` — S08: Stripe rows in `past_due | unpaid`
  with `EndedAt IS NULL`, inside or past grace. Feeds the status
  endpoint's `pastDue` / `pastDuePlan` / `graceEndsAt`.

**Past-due grace (S08).** A failed renewal no longer drops a payer to Free
at once. The first `invoice.payment_failed` (or a `subscription.updated`
to `past_due`, whichever lands first) stamps `PastDueGraceEndsAt =
failure + Subscription:PastDueGraceDays` (appsettings, default **7**, owner
decision Q4); Stripe's retries inside the window do not move it. Every
status write goes through `UserSubscription.ApplyStatus`, so the window
follows webhooks, Stripe re-syncs and local updates alike. After the
window the user reads Free, but `/api/subscription/status` still reports
`pastDue: true` with the plan at stake, and the SPA's app-shell banner
(`PastDueBanner.svelte`) links to the card update. A paid invoice
(`invoice.payment_succeeded`) returns the row to `active` and clears the
window.
- `LiveSubscriptions()` — the subscription still exists: `Status` in
  `active | trialing | past_due | unpaid` and `EndedAt IS NULL`.

- `StripeCustomerRows()` — rows backed by a real Stripe customer:
  `Source = stripe` with a non-empty `StripeCustomerId`, newest first.
  Billing history, invoice-download ownership and customer reuse at
  checkout start here, never from "the user's first row" — an
  `admin_grant` row has no Stripe customer (S12: its Stripe ids are null;
  rows from before S12 carried a synthetic `admin_<aspNetUserId>`).

Readers pick the newest matching row by `CreatedAt`, ties broken by `Id`
(newest first) — the lifecycle service, upcoming billing, the profile DTO,
the admin endpoint and entitlement enforcement (`GetPlanFeaturesAsync`,
`GetLimitsAsync`) all use `NewestFirst()`, so they agree on the row; plan change and cancel call Stripe with the subscription id
of the row they change. `GetUserSubscriptionAsync` syncs with Stripe only
for a `Source = stripe` row. The profile DTO
(`UserManager`) and the admin user list show the `ActiveSubscriptions()`
row. Upcoming billing calls Stripe only for a `Source = stripe` row.

### Complimentary plans (admin grants, S12)

`PUT /api/admin/subscriptions/users/{aspNetUserId}/plan` (Admin/SuperAdmin)
is the only way to give a user a plan without paying:

- `basic | pro | enterprise` creates a `Source = admin_grant` row — status
  `active`, a one-month period, amount 0 and **null**
  `StripeSubscriptionId` / `StripeCustomerId` / `StripePriceId` (the unique
  index on the subscription id is filtered to non-null values) — or changes
  the user's live grant in place. A live grant whose period has run out is
  renewed for a month. Grants never lapse at Stripe (webhooks and the lapse
  job skip non-Stripe rows); a paid checkout supersedes one (S02).
- `free` ends every live grant (`canceled`, `EndedAt`) — also when a live
  Stripe row sits beside it, which it leaves untouched; with no grant it
  changes nothing (beside a Stripe row it is refused, below). Ended rows are
  history and are never resurrected.
- A user with a live `Source = stripe` row (`active | trialing | past_due |
  unpaid`, no `EndedAt`) gets **409 `STRIPE_SUBSCRIPTION_ACTIVE`** for
  anything but ending a grant — even
  when the row's period has run out locally, which usually means its
  renewal webhook is late. No field of the Stripe row (plan, status,
  period) is ever rewritten here and no grant is created beside it: Stripe
  would keep billing and the next webhook would undo it. Change or cancel
  it at Stripe first; once `customer.subscription.deleted` ends the row, a
  grant can be given.
- A grant left beside a live Stripe row (written before that rule) is
  ended by the renewal: `customer.subscription.updated` or
  `invoice.payment_succeeded` that leaves the Stripe row entitled ends every
  live grant of the user with an `admin_grant_superseded` history entry,
  the same way checkout-completed does.
- Unknown or internal plan ids are 400 `INVALID_PLAN`.
- Every grant, change, revocation and refusal is written to the admin audit
  log (`AdminSubscriptionGrant`, `…GrantChange`, `…GrantRevoke`,
  `…GrantRefused`; entity `UserSubscription`, old/new values as JSON).

The user sees it as complimentary: `/api/subscription/status` returns
`complimentary: true`, and the billing page shows "Complimentary" with a $0
price and hides the Stripe actions (change plan, cancel, payment methods).
`/api/subscription/update` and `/cancel` answer **409
`COMPLIMENTARY_PLAN`** for a grant without calling Stripe.

Sibling entities: `PaymentRecord` (per-charge history),
`UserPaymentMethod` (saved cards).

## Stripe integration

### `PaymentService` (`Services/Users/PaymentService.cs`)

Wraps the Stripe SDK over the injected `IStripeClient` (see "Stripe
client seam" below). Validates the resolved key at construction (throws
in Development/Production when it is missing). Wraps:

- `CustomerService` — create / retrieve customer
- `PaymentIntentService` — direct charges
- `RefundService` — refunds

**Test/dev**: if no Stripe key is configured (E2E suite, dev
without billing), every method gracefully no-ops or returns a
configured stub instead of throwing. The rest of the app stays
functional — billing just isn't usable.

### Stripe client seam (`Extensions/StripeServiceCollectionExtensions.cs`)

One singleton `IStripeClient` (a `StripeClient` over Stripe.net's pooled
`SystemNetHttpClient`) is registered by `AddStripeClient()`, next to a
singleton `StripeApiSettings` that resolves the credentials once:
secret key = env-specific (`Stripe:TestSecretKey` in Development,
`Stripe:LiveSecretKey` elsewhere) → `Stripe:SecretKey` →
`STRIPE_SECRET_KEY`; plus `Stripe:PublishableKey` and
`Stripe:WebhookSecret`. Every Stripe.net service is built as
`new XService(stripeClient)`; nothing reads or writes the process-global
`StripeConfiguration.ApiKey`/`StripeClient`, and
`StripeSeamScanTests` fails the unit gate if a parameterless
`new XService()` (which would bind to that unconfigured global client)
reappears. Key changes need a backend restart (the client is a singleton).

**Tests** swap the client for the simulator in
`Tests/Unit/Billing/Stripe/`: `FakeStripeHandler` (method + path →
recorded JSON, records every request, unrouted calls fail loudly),
`StripeFixtures` (the recorded JSON under `fixtures/`, shaped after the
Stripe.net 47.3.0 models), `StripeWebhookSigner` (`t=…,v1=HMAC-SHA256`,
verified by the real `EventUtility.ConstructEvent`) and `StripeSimulator`
(a small stateful Stripe: catalogue seeded from `SubscriptionPlanCatalog`,
customers, checkout sessions, `CompleteCheckout` → signed
`checkout.session.completed`). A `WebApplicationFactory` swaps it in with
`builder.UseStripeSimulator(sim)`; unit tests pass `sim.Client` /
`sim.Settings` to constructors. No test reaches the network.

### `SubscriptionManagementService`
(`Services/Users/Subscriptions/`)

Owns the whole subscription lifecycle:

- `CreateCheckoutSessionAsync` — issues a Stripe Checkout session
  for a new subscription. Redirect URL points to `/checkout/success`
  or `/checkout/cancel`.
- `UpdatePlanAsync` — proration handled by Stripe; this just calls
  Stripe + updates the local mirror.
- `CancelAsync` — `cancel_at_period_end = true` (soft) by default;
  `immediate = true` for admin force-cancel.
- `RenewAsync`, `ReactivateAsync` — same pattern.

`SubscriptionManagementService.Webhooks.cs` handles inbound
Stripe events — the canonical `UserSubscription` row is rebuilt
from Stripe-as-source-of-truth on every event.

## Webhook

`POST /api/subscription/webhook` (`SubscriptionController`):

1. Reads raw body + `Stripe-Signature` header.
2. Verifies via
   `Stripe.EventUtility.ConstructEvent(json, signature, webhookSecret)`.
   `webhookSecret` from `Stripe:WebhookSecret`.
3. Hands the verified event to `StripeWebhookProcessor` (S04, FIND-106),
   which makes each event exactly-once and atomic: it inserts the
   `ProcessedStripeEvents` marker **first**, runs the handler, and commits
   both in ONE transaction. The marker's primary key on the event id is the
   guard — a replay (sequential, or concurrent: the second insert blocks on
   the key and then fails it) is acknowledged `200` with no work. A handler
   failure rolls back its writes and the marker, answers `500`, and Stripe's
   redelivery retries it. Handlers that open "their own" transaction join
   the webhook's through `Infrastructure/AmbientTransaction` (a savepoint
   inside it; their own transaction when called directly). Subscription
   caches are invalidated, and the handlers' success metrics recorded
   (`AmbientTransaction.AfterCommitAsync`), only after the commit — a
   rolled-back or retried event is never counted.
4. Dispatches by `event.Type` to `SubscriptionCheckoutService`:
   - `checkout.session.completed` →
     `HandleCheckoutSessionCompletedAsync`. It resolves the row by
     `StripeSubscriptionId` (Stripe rows only), else creates a new
     `Source = stripe` row. A live `admin_grant` row is ended
     (`Status = canceled`, `EndedAt`, an `admin_grant_superseded` history
     entry), never adopted, so later Stripe events reach the paid row
     (FIND-096). Each completion writes a `checkout_completed` history row
     linked to the resolved row.

     **One live subscription per user (S03, FIND-083).** If the user
     already has a *different* live `Source = stripe` row, the handler
     asks Stripe about that recorded subscription first:
     - still live at Stripe → the recorded subscription is kept and the
       NEW one is cancelled at Stripe (`prorate`, `invoice_now`), a
       `duplicate_subscription_canceled` history row is written on the
       kept row, and the user gets an in-app notice pointing at Change
       Plan. Redelivery is idempotent (history is de-duplicated by the
       duplicate id; an already-cancelled duplicate is not cancelled
       again).
     - ended / missing at Stripe (a missed `subscription.deleted`) → the
       local row is closed (`stale_subscription_closed` history) and the
       new subscription is recorded.
     - any other Stripe error propagates, so Stripe retries the webhook.

     The write runs in a transaction under a per-user
     `sp_getapplock` (SQL Server) and re-checks for another live row under
     the lock; losing that race loops once back to the duplicate path.
     The recording half lives in `SubscriptionCheckoutRecorder`.
   - `customer.subscription.updated` →
     `HandleSubscriptionUpdatedAsync` (mirrors status, period, price,
     amount and interval). **The plan follows the price (S04):** the new
     price maps to a catalog plan through the `plan_id` metadata the app
     stamps on its prices and products — read from the payload, else from
     Stripe (`ISubscriptionStripeContext.ResolvePlanIdForPriceAsync`, cached
     per price). A price mapping to no catalog plan is logged as an error,
     counted (`subscription_update_unknown_price`) and leaves `PlanId` —
     and the row's price, amount and interval — unchanged, so every later
     event on that price is re-resolved and reported again until the price
     is tagged with a catalog `plan_id`. A plan or status change writes one `subscription_updated`
     history row (`plan_changed` / `status_change`). When the new plan and
     interval are the row's pending ones (S10), the scheduled downgrade has
     taken effect and the pending fields are cleared.
   - `customer.subscription.deleted` →
     `HandleSubscriptionDeletedAsync` (sets `Status = canceled` +
     `EndedAt`, clears any pending downgrade).
   - `subscription_schedule.released` / `subscription_schedule.canceled` →
     `HandleSubscriptionScheduleEndedAsync` (S10). If the schedule is a
     row's `PendingScheduleId` (e.g. the downgrade was undone in the Stripe
     dashboard), the pending downgrade is cleared with a
     `pending_change_canceled` history row; any other schedule is ignored.
     **Subscribe the webhook endpoint to these two events in the Stripe
     dashboard.**
   - `invoice.payment_failed` →
     `HandlePaymentFailedAsync` (sets `Status = past_due` and opens the
     S08 grace window on the first failure, fires a
     notification — see [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md)).

Two additional internal webhooks accept API-key auth for async
retry of payment / subscription processing:

- `POST /api/subscription/webhook/payment`
- `POST /api/subscription/webhook/subscription`

## Enforcement

`ISubscriptionEnforcementService` is the **single source of truth**
for feature gating. Callers ask:

```csharp
if (await _enforcement.CanUseAIFeaturesAsync(userId)) { … }
if (await _enforcement.CanCreateScrapersAsync(userId)) { … }
```

Each method checks:

1. The user's `Roles` — `Admin` / `SuperAdmin` short-circuit to
   true.
2. The user's active `UserSubscription.PlanId`.
3. The lookup against `PlanFeaturesConfig`.

Quantity-bounded checks (`favorites`, `alerts`, `saved-searches`)
return remaining-quota integers, not just bool. The frontend's
`subscriptionLimitService` mirrors these locally to avoid an extra
round-trip per UI action, but the server is authoritative.

**Rule**: never inline a plan check (`user.PlanId == Pro`) — always
go through `ISubscriptionEnforcementService`. Plan logic changes
in one place.

## Hangfire — Pro deactivation reaper

`ProSubscriptionDeactivationJob` (Hangfire, hourly at `:15`, queue
`maintenance`):

- For each user whose subscription has lapsed
  (`CanUseAIFeaturesAsync == false`):
  - Find their **Pro-only `AlertSubscription` rows**
    (`DealWatch`, `SimilarBoatWatch`, `MarketWatch`).
  - Mark them inactive (don't delete — preserve for re-activation
    on plan upgrade).
  - Record an `AlertSubscriptionAudit` row with
    `action = "auto_deactivated"`, `reason = "pro_subscription_lapsed"`.
- Idempotent — running it twice does nothing the second time.

See [ALERTS_NOTIFICATIONS.md](./ALERTS_NOTIFICATIONS.md) for what
each Pro alert kind does.

## Customer surface

### `SubscriptionController` (`/api/subscription`)

User-facing endpoints:

| Endpoint | Purpose |
|---|---|
| `POST /create-checkout-session` | Get a Stripe Checkout redirect URL. `409 SUBSCRIPTION_EXISTS` (`error.details = {currentPlanId, currentStatus, requestedPlanId}`) when the user already has a live Stripe subscription — local rows are verified at Stripe first and stale ones closed (S03) |
| `POST /subscribe`, `PUT /update`, `POST /cancel` | Direct lifecycle ops |
| `GET /billing-history`, `GET /upcoming-billing` | History + next-invoice preview |
| `GET /usage` | Quota usage per feature (favorites / alerts / etc.) |
| `POST /webhook` | Stripe webhook (no auth — signature-verified) |

**Plan changes (S10, FIND-103).** `PUT /update` with a new plan and/or
interval is an upgrade or a downgrade (`SubscriptionPlanCatalog.IsDowngrade`:
a lower tier by `SortOrder` is a downgrade, a higher one an upgrade; on the
same tier annual → monthly is a downgrade, monthly → annual an upgrade).

- **Upgrade — now.** The price is swapped with
  `proration_behavior=always_invoice`: the prorated difference is invoiced
  immediately and the row moves to the new plan at once.
- **Downgrade — at the period end.** The subscription is put on a Stripe
  Subscription Schedule (`from_subscription`), updated to two phases: the
  current period on the current price (unchanged, `proration_behavior=none`),
  then the new price for one iteration, `end_behavior=release` (the
  subscription then renews on the new price by itself). The row keeps its
  plan — and its entitlements — and records `PendingPlanId` /
  `PendingInterval` / `PendingChangeAt` / `PendingScheduleId`; history
  `downgrade_scheduled`. The `customer.subscription.updated` at the period
  end moves the plan (S04) and clears the pending fields. If the phase update
  fails, the new schedule is released again.
- A downgrade of a subscription already set to cancel at the period end is
  refused (400): reactivate first. A plan change and a cancellation cannot be
  sent in one request.
- **Replacing a pending downgrade.** Choosing the current plan again
  (`pending_change_canceled`), upgrading, downgrading to another plan, or
  cancelling at the period end first releases the schedule (Stripe refuses
  `cancel_at_period_end` on a schedule-managed subscription).

`GET /status` exposes `pendingPlan`, `pendingInterval` and `pendingChangeAt`
(UTC ISO-8601); the billing page's Current Plan card names the date and
offers "Keep <plan>".

Code-derived until a live test-mode walk: Stripe's phase transition at
renewal (the simulator models it as `AdvanceToPeriodEnd`).

### `BillingController` (`/api/billing`)

Card management (S09, FIND-102 / FIND-022): `POST /api/billing/portal-session`
(`[RequiresBilling]`) takes `{ returnUrl }` — an absolute URL on an allowed SPA
origin whose path is `/app/billing` — resolves the Stripe customer from the
caller's subscription row (keyed by AspNetUserId; live row first, then the
newest), and returns `{ url }` for Stripe's hosted Customer Portal. The SPA
never renders card inputs. `409 NO_BILLING_ACCOUNT` when the user has never had
a Stripe customer, `400` for a bad return URL, `502 BILLING_PORTAL_FAILED` when
Stripe refuses (e.g. the portal is not configured in the dashboard).

User-facing invoice surface:

- `GET /invoices/{invoiceId}/pdf` — ownership-validated proxy of
  the Stripe-hosted invoice PDF.

### Admin

`AdminPaymentsController` + `AdminSubscriptionsController` (admin
auth required) — operational read views over `UserSubscription`,
`PaymentRecord`, and Stripe lookups. No write ops bypass Stripe
events — admin can trigger a `CancelAsync` but it routes through
the same Stripe API + webhook → local mirror update path.

## Frontend

| Route | Purpose |
|---|---|
| `/subscription` | Public plan comparison + select-plan |
| `/checkout` | Stripe Checkout success / cancel landing |
| `/app/billing` | Authenticated billing dashboard (invoices, methods, upgrade) |

Plan changes for an existing subscriber never start a second Checkout
(S03). `createCheckoutSession` returns `code: 'SUBSCRIPTION_EXISTS'`
silently; `/pricing` and `/checkout` then route to
`/app/billing?change_plan=<id>` (`planChangeUrl` in
`$lib/utils/planChange.ts`), and the billing page opens the upgrade
(`UpgradeDialog`) or downgrade dialog, which `PUT /api/subscription/update`.

Stores: `subscriptionStore.svelte.ts` (current plan + usage +
limit-check helpers). Components: `frontend/src/lib/components/billing/`,
`frontend/src/lib/components/subscription/`,
`frontend/src/lib/components/pricing/`.

`subscriptionLimitService` is a thin frontend service that calls
`/api/subscription/usage` once per session and answers
`canUseAI()` / `canCreateScraper()` synchronously, with a
fallback hit on `/usage` on transitions.

## File map

| Concern | Path |
|---|---|
| Subscription entity | `Models/Subscription/UserSubscription.cs` |
| Plan enum | `Models/Enums/SubscriptionPlanId.cs` |
| Payment service | `Services/Users/PaymentService.cs` |
| Lifecycle service | `Services/Users/Subscriptions/SubscriptionManagementService.cs` (+ `.Webhooks.cs`) |
| Enforcement | `Services/Users/SubscriptionEnforcementService.cs` |
| Reaper job | `Jobs/ProSubscriptionDeactivationJob.cs` |
| User controller | `Controllers/Users/SubscriptionController.cs` |
| Billing controller | `Controllers/Billing/BillingController.cs` |
| Admin payments | `Controllers/Admin/AdminPaymentsController.cs` |
| Admin subs | `Controllers/Admin/AdminSubscriptionsController.cs` |
| Predefined plans | `Services/Users/Subscriptions/PredefinedPlans.cs` |
| Frontend store | `frontend/src/lib/stores/subscriptionStore.svelte.ts` |
| Frontend service | `frontend/src/lib/services/subscriptionLimitService.ts` |

## Gotchas

- **Stripe is the source of truth**. The local `UserSubscription`
  row is a mirror. If they disagree, replay the latest
  `customer.subscription.updated` event for that user (admin
  surface has a "resync from Stripe" action).
- **Webhook secret rotation requires zero downtime** — Stripe lets
  you have two active signing secrets at once during rotation.
  Update `.env`, restart backend, then revoke the old secret in
  Stripe.
- **Test cards**: in dev/test mode, use `4242 4242 4242 4242` (any
  future expiry, any CVC). Stripe Checkout in test mode is
  automatic when `Stripe:TestSecretKey` is the active key.
- **Don't ship a Stripe webhook signature bypass** even for tests —
  the test factory uses a stub `IStripeEventVerifier` that returns
  pre-built events, not a real signature bypass on the controller.
- **Pro-tier alerts**: lapsing a subscription leaves the
  `AlertSubscription` rows in place (deactivated). Re-upgrading
  reactivates them. Don't delete them on lapse.
