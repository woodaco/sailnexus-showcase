# Alerts & Notifications

Two background services + a domain-event outbox + a per-channel
dispatcher carry signal from "something interesting happened" all the
way to a push notification on a user's phone. Everything stages
through the database for replay + audit.

## End-to-end flow

```
write-side service emits a CatalogDomainEvent (e.g. ListingPriceDropped)
    ↓
AlertMatcherBackgroundService drains pending events in batches
    ↓ EventKindRouter.RoutesFor(eventType) → one or more AlertSubscriptionKinds
    ↓ IAlertMatchStrategy per Kind queries subscriptions whose CriteriaJson matches
    ↓ produces NotificationEvent rows (one per matched subscription)
    ↓
NotificationDispatcherBackgroundService picks up pending NotificationEvents
    ↓ resolves per-user preferences (channels, frequency, quiet hours, rate limits)
    ↓ applies digest grouping if EmailFrequency/PushFrequency != Instant
    ↓ DigestFlushJob (Hangfire, every 5 min) emits held digests when due
    ↓
INotificationChannelAdapter dispatches to channel (in-app, email, web-push)
    ↓ in-app → NotificationHub (SignalR)
    ↓ email → SMTP / provider
    ↓ push → web-push (VAPID keys from WebPushReadinessHostedService)
```

## Domain-event outbox

| Table | Purpose |
|---|---|
| `CatalogDomainEvents` | Source-of-truth for every alertable change. Written transactionally with the underlying state change (price drop, new listing, status change, etc.). Status: `Pending → Processed | Failed`. |
| `NotificationEvents` | Per-user per-kind notifications. Produced by the matcher, consumed by the dispatcher. Has its own status machine. |
| `NotificationDeliveries` | One row per (event × channel) attempt. Records `Sent / RateLimited / Failed / Held / Deferred`. Audit and rate-limit accounting. |

The outbox pattern means **never call the alerts pipeline directly** —
write a `CatalogDomainEvent` row inside the same transaction as the
state change, and let `IOutboxNotifier.Notify()` kick the matcher
loop.

`CatalogDomainEventTtlCleanupJob` (Hangfire, daily 03:00) sweeps
processed events older than 30 days when the retention flag is on.

## Alert subscriptions

`Models/Alerts/AlertSubscription.cs` is **polymorphic via `Kind`**:

- `Kind` is an enum: `Universal` (kind 0, matches every event), plus
  user-created kinds 1–5 (e.g. `SavedSearch`, `SimilarBoatWatch`,
  `PriceDropOnFavorite`, etc.).
- `CriteriaJson` shape is determined by `Kind` and validated at write
  time. Don't widen this column — add a new `Kind` instead.
- `CriteriaHash` is a SHA-256 of `Kind + '|' + normalized CriteriaJson`,
  persisted to prevent duplicate subscriptions.
- `IsPro` is computed at insert from `Kind` — Pro-only kinds are
  deactivated by `ProSubscriptionDeactivationJob` (Hangfire, hourly at
  :15) when a user's Pro plan lapses.

### Adding a new alert kind

1. Add an enum member to `Models/Alerts/AlertSubscriptionKind.cs`.
2. Decide whether the new kind is Pro-only — flip
   `AlertSubscriptionMap.IsPro` mapping if so.
3. Define the `CriteriaJson` shape as a typed DTO under
   `DTOs/Alerts/Criteria/`.
4. Implement `IAlertMatchStrategy` for that kind — given a
   `CatalogDomainEvent`, return matched `NotificationEvent`s.
5. Register the strategy in
   `Extensions/ServiceCollectionExtensions.cs`.
6. Update `EventKindRouter.RoutesFor` so the relevant `EventType`
   routes to the new kind.
7. Frontend: extend the subscription-builder UI under
   `frontend/src/lib/components/alerts/`. Store:
   `alerts` route group + `notificationManagementStore.svelte.ts`.

## NotificationDispatcher — resolution + delivery

`Services/Alerts/NotificationDispatcherBackgroundService.cs` is the
fan-out layer. Per `NotificationEvent`, it:

1. **Resolves preferences** — `INotificationPreferenceResolver` merges
   user-global prefs with per-kind overrides (see
   `Controllers/Notifications/NotificationPreferencesController.cs`).
2. **Applies quiet hours** — if `HoldForQuietHours`, the event is
   deferred to `QuietHoursHoldUntilUtc`.
3. **Applies rate limits** — `MaxPerDay` per
   `(UserId, DeliveryChannel)`. Excess deliveries are recorded as
   `RateLimited` (audit trail), not dropped silently.
4. **Routes per channel** — Email / Push / InApp via
   `INotificationChannelAdapter`. Adapters return
   `ChannelSendResult` (`Sent | TransientFailure | PermanentFailure`).
5. **Digesting** — if `EmailFrequency` or `PushFrequency` is `Hourly`
   or `Daily`, the event is parked. `DigestFlushJob` (Hangfire, every
   5 min) emits the rollup when the digest window elapses.

In-app notifications are **always instant** regardless of frequency
setting — the digest model only applies to email and push.

## Web push (VAPID)

- `WebPushReadinessHostedService` initializes VAPID keys at startup
  (creates new keys + persists to `dotnet user-secrets` if not
  present).
- `PushSubscriptionController` (`/api/push`) accepts browser-side
  `PushSubscription` registrations (endpoint, p256dh, auth keys).
- The push adapter signs payloads with VAPID and POSTs to the
  browser's push endpoint. Transient failures (410 Gone, 404) are
  permanent — the subscription is marked dead in
  `PushSubscriptions` and not retried.

## In-app notifications via SignalR

`NotificationHub` (`/notification-hub`) is the in-app channel. It
also doubles as the broadcast surface for the [Voyage](./VOYAGE.md)
subsystem (`JourneyEventReceived`, `JourneyMilestoneUnlocked`,
`JourneyStageAdvanced`) — these reuse the per-user group.

Frontend store: `notificationStore.svelte.ts` (live)
+ `notificationsStore.svelte.ts` (history) +
`notificationManagementStore.svelte.ts` (preferences).
Toast surface: `toastStore.svelte.ts` + `frontend/src/lib/components/notifications/`.

## Where the code lives

| Area | Path |
|---|---|
| Subscription model | `Models/Alerts/AlertSubscription*.cs` |
| Subscription manager | `Managers/Concrete/AlertSubscriptionManager.cs` |
| Subscription controller | `Controllers/Alerts/AlertSubscriptionsController.cs` |
| Matcher service | `Services/Alerts/AlertMatcherBackgroundService.cs` |
| Match strategies | `Services/Alerts/Strategies/I AlertMatchStrategy.cs` + per-kind impls |
| Event kind router | `Services/Alerts/EventKindRouter.cs` |
| Dispatcher service | `Services/Alerts/NotificationDispatcherBackgroundService.cs` |
| Channel adapters | `Services/Alerts/Channels/I NotificationChannelAdapter.cs` + per-channel impls |
| Digest flush | `Jobs/DigestFlushJob.cs` (Hangfire, every 5 min) |
| Push controller | `Controllers/Notifications/PushSubscriptionController.cs` |
| Push readiness | `Services/Notifications/WebPushReadinessHostedService.cs` |
| In-app hub | `Hubs/NotificationHub.cs` |
| User preferences | `Controllers/Notifications/NotificationPreferencesController.cs` |
| Frontend stores | `frontend/src/lib/stores/notification*Store.svelte.ts`, `toastStore.svelte.ts` |
| Frontend routes | `frontend/src/routes/app/alerts/`, `frontend/src/routes/app/notifications/` |
| Admin scraper alerts | `Controllers/Notifications/ScraperAlertsController.cs` (operational, distinct from user alerts) |

## Operational notes

- **Backlog spikes**: `AlertMatcher` runs in batches (size hardcoded
  near the top of `AlertMatcherBackgroundService.cs`). If you see
  pending `CatalogDomainEvents` piling up, the matcher is either
  CPU-bound on a slow strategy or blocked on DB. Check
  `/admin/system/jobs` and event timestamps.
- **Replay**: because the outbox is persistent, you can replay a
  range by flipping `CatalogDomainEvent.Status` back to `Pending`.
  Test in dev only — replay produces real notifications.
- **Pro-only alerts** stop sending when the subscription lapses, but
  the row stays in `AlertSubscriptions` (deactivated) so it can be
  re-enabled if the user upgrades again.
