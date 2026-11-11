# The Voyage — Journey Timeline Subsystem

SailNexus ships a rich "voyage" experience — a dedicated `/app/voyage` page
(`frontend/src/routes/app/voyage/+page.svelte`) plus a preview card on the
dashboard — that aggregates every activity a user has taken into a single
animated, data-driven timeline. Key pieces for contributors:

- **Backend DTOs**: `DTOs/Journey/*` — single canonical `JourneyEvent` schema,
  enums, and the source of truth for event type → icon/gradient/category in
  `JourneyEventMetadata.cs`.
- **Collectors**: `Managers/Concrete/Journey/Collectors/*` — one file per
  activity source (views, favorites, broker inquiries, showings, surveys,
  financing, etc.). Add a new event type by creating a new
  `IJourneyEventCollector` implementation — it's auto-registered via reflection
  in `Extensions/ServiceCollectionExtensions.cs`.
- **Manager**: `Managers/Concrete/JourneyManager.cs` — orchestrates collectors,
  runs stage/milestone/insights/thread calculators, exposes
  `GetJourneyAsync` (paginated feed) and `GetSummaryAsync` (one-shot bootstrap).
- **Controller**: `Controllers/Journey/JourneyController.cs` — `/api/journey`,
  `/api/journey/summary`, `/api/journey/milestones`, `/api/journey/insights`,
  `/api/journey/thread/{key}`, `/api/journey/boat/{id}`.
- **SignalR**: `Services/Journey/JourneyLiveBroadcaster.cs` reuses
  `NotificationHub`'s per-user group to push live `JourneyEventReceived`,
  `JourneyMilestoneUnlocked`, and `JourneyStageAdvanced` events. Call it from
  any write service to make new activity flash onto the globe in real time.
- **Frontend**: `frontend/src/lib/components/dashboard/journey/*` — hero globe
  with animated SVG sailboat (Leaflet + GSAP), time scrubber with autoplay,
  stage tracker, commendations panel, and the four top-level views the
  `JourneyViewSwitcher` toggles between — **Boats** (`JourneyBoatsView`),
  **Ports** (`JourneyPortLogView`), **Story** (`JourneyLogbookView`), and
  **Rewards** (`JourneyRewardsView`). State lives in
  `frontend/src/lib/stores/journeyStore.svelte.ts` (Svelte 5 runes).

**Important**: Milestones and stages are **computed from aggregates**, not
persisted. No new tables are required to add or change milestone rules —
edit `JourneyMilestoneCalculator.cs` or `JourneyStageCalculator.cs`.
