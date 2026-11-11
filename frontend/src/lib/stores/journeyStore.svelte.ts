import { apiService } from '$lib/services/apiService';
import { signalrService } from '$lib/services/signalrService.svelte';
import { JourneyHubMethods } from '$lib/constants/signalr';
import { logger } from '$lib/utils/logger';
import { toastStore } from '$lib/stores/toastStore.svelte';
import {
  normalizeJourneyEvent,
  toJourneyStageCode,
  type JourneyCallout,
  type JourneyEvent,
  type JourneyEventCategoryValue,
  type JourneyEventTypeValue,
  type JourneyMilestone,
  type JourneyStage,
  type JourneyStageCodeValue,
  type JourneyStageGateProgress,
  type JourneyThread,
  type JourneyInsights
} from '$lib/types/journey';
import {
  classifyLegs,
  eventsToWaypoints,
  interpolateSailboatPosition,
  nearestPortName,
  totalNauticalMiles,
  type LatLng,
  type LegKind
} from '$lib/components/dashboard/journey/journeyGeoUtils';
import {
  DEFAULT_PLAYBACK_DURATION_MS,
  LIVE_SPLASH_DURATION_MS
} from '$lib/components/dashboard/journey/journeyConstants';
import {
  buildDreamBoatEntries,
  indexDreamMatchesByKey,
  type DreamBoatRawItem
} from '$lib/services/dreamBoatService';

const log = logger.scoped('JourneyStore');

/**
 * Consolidated deep-dive tab identifiers. Threads + Dream Boats merged into
 * "boats"; Logbook → "story"; Port Log → "ports"; Insights + Commendations
 * merged into "rewards". Atlas stays its own top-level route at /app/atlas.
 */
export type JourneyView = 'boats' | 'ports' | 'story' | 'rewards';

export interface DreamBoatEntry {
  id: number;
  userFavoriteBoatId: number;
  boatId: number;
  make: string;
  model: string | null;
  year?: number | null;
  thumbnailUrl?: string | null;
  maxPrice?: number | null;
  minYear?: number | null;
  maxYear?: number | null;
  minLengthFeet?: number | null;
  maxLengthFeet?: number | null;
  alertEnabled: boolean;
  createdAt: string;
  /** Recent listings that matched this dream — surfaced below the card. */
  recentMatches: Array<{
    boatListingId: number;
    title: string;
    price: number | null;
    currency: string | null;
    thumbnailUrl: string | null;
    location: string | null;
    listedAt: string;
  }>;
}

export type JourneyPlayback =
  | { kind: 'idle'; cursorMs: number }
  | { kind: 'playing'; cursorMs: number; speed: number }
  | { kind: 'paused'; cursorMs: number }
  | { kind: 'scrubbing'; cursorMs: number }
  | { kind: 'ended'; cursorMs: number };

export interface JourneyFilters {
  categories: Set<JourneyEventCategoryValue>;
  types: Set<JourneyEventTypeValue>;
  boatIds: Set<number>;
  dateFrom: string | null;
  dateTo: string | null;
  text: string;
}

/**
 * Central client-side store for The Voyage. Uses Svelte 5 runes ($state / $derived)
 * so every component reactively re-renders when the underlying journey data changes.
 */
class JourneyStore {
  events = $state<JourneyEvent[]>([]);
  threads = $state<JourneyThread[]>([]);
  milestones = $state<JourneyMilestone[]>([]);
  stages = $state<JourneyStage[]>([]);
  insights = $state<JourneyInsights | null>(null);
  currentStage = $state<JourneyStageCodeValue | null>(null);
  stageGate = $state<JourneyStageGateProgress | null>(null);
  callouts = $state<JourneyCallout[]>([]);

  activeView = $state<JourneyView>('story');
  playback = $state<JourneyPlayback>({ kind: 'idle', cursorMs: Number.POSITIVE_INFINITY });
  /** Target wall-time for a full voyage replay at 1x speed. */
  playbackTargetDurationMs = $state<number>(DEFAULT_PLAYBACK_DURATION_MS);
  /** Speed multiplier, orthogonal to the duration target. */
  playbackSpeed = $state<number>(1);
  selectedEventId = $state<string | null>(null);
  selectedThreadKey = $state<string | null>(null);

  filters = $state<JourneyFilters>({
    categories: new Set(),
    types: new Set(),
    boatIds: new Set(),
    dateFrom: null,
    dateTo: null,
    text: ''
  });

  /** Dream boat list — loaded lazily when the user opens the Dream Boats tab. */
  dreamBoats = $state<DreamBoatEntry[]>([]);
  dreamBoatsLoading = $state(false);

  loading = $state(false);
  loadingMore = $state(false);
  error = $state<string | null>(null);
  nextCursor = $state<string | null>(null);
  dateRangePreset = $state<'7d' | '30d' | 'all'>('all');

  /** Flashes briefly when a live event arrives — consumed by the hero globe. */
  lastLiveSplashEventId = $state<string | null>(null);

  private liveHandlersAttached = false;
  private liveEventHandler: ((evt: unknown) => void) | null = null;
  private liveMilestoneHandler: ((m: unknown) => void) | null = null;
  private liveStageHandler: ((s: unknown) => void) | null = null;

  /** Events in chronological (oldest → newest) order — the voyage sequence. */
  chronological = $derived(
    this.events.slice().sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime())
  );

  /**
   * Events that belong to the currently-selected thread — Logbook-only. The
   * globe, scrubber, and playback always use the full {@link events}/
   * {@link chronological} lists; threads only filter the log feed and drive
   * visual emphasis on the globe via {@link highlightedEventIds}.
   */
  threadScopedEvents = $derived.by(() => {
    if (!this.selectedThreadKey) return this.events;
    return this.events.filter((e) => e.threadKey === this.selectedThreadKey);
  });

  /**
   * Set of event ids belonging to the selected thread. The globe uses this to
   * brighten matching markers and dim the rest, while the full voyage
   * continues to render on the course line and the scrubber.
   */
  highlightedEventIds = $derived.by<Set<string>>(() => {
    if (!this.selectedThreadKey) return new Set();
    const ids = new Set<string>();
    for (const e of this.events) {
      if (e.threadKey === this.selectedThreadKey) ids.add(e.id);
    }
    return ids;
  });

  /**
   * Waypoints for the hero globe, sailboat, course polyline, and scrubber.
   * Always the FULL voyage — thread selection no longer narrows the course.
   */
  waypoints = $derived(eventsToWaypoints(this.events));

  /**
   * Dream-boat match glyphs. Every DreamBoatListingMatched event (type 43)
   * with real coordinates becomes a gold glyph on the hero globe, standalone
   * from the user's own voyage waypoints — rendered in a different style so
   * the user can spot "the thing I'm hunting for has appeared" at a glance.
   */
  dreamMatchWaypoints = $derived(
    eventsToWaypoints(this.events.filter((e) => e.type === 43))
  );

  /**
   * Unscoped waypoints — drives the page-hero totals so the big stats row
   * stays consistent even when the user scopes the globe to a thread.
   */
  allWaypoints = $derived(eventsToWaypoints(this.events));

  /**
   * Leg kinds parallel to waypoints — one entry per segment between adjacent
   * waypoints, classified as sail or fly based on whether either endpoint is
   * inland. Drives the flight-mode rendering in the course polyline + marker.
   */
  legKinds = $derived<LegKind[]>(classifyLegs(this.waypoints));

  /**
   * The kind of the leg the sailboat/plane is CURRENTLY on during playback
   * or scrubbing — drives icon swaps and HUD alt/bearing branching.
   */
  currentLegKind = $derived.by<LegKind | null>(() => {
    const { reachedIndex } = this.sailboatPosition;
    if (reachedIndex < 0 || reachedIndex >= this.legKinds.length) return null;
    return this.legKinds[reachedIndex];
  });

  /** Total voyage nautical miles — always unscoped (macro stat). */
  totalNauticalMiles = $derived(Math.round(totalNauticalMiles(this.allWaypoints)));

  /**
   * Nautical miles for just the highlighted thread — used by the globe HUD
   * to show a secondary "thread distance" stat when a thread is selected.
   */
  highlightedNauticalMiles = $derived(
    Math.round(totalNauticalMiles(eventsToWaypoints(this.threadScopedEvents)))
  );

  /**
   * Set of boat listing ids that are currently in an "active pursuit" state —
   * either the user has explicitly marked them as Pursuing (via the status
   * control) or they have a committing event like a broker inquiry, showing
   * request, or survey request. Drives the active-pursuit ring styling on
   * the hero globe and the Active Pursuit banner on Threads cards.
   *
   * Walks events chronologically so that a later Passed state wins over an
   * earlier Pursuing state on the same boat — the user can toggle in/out of
   * pursuit and we should respect the latest answer.
   */
  activePursuitBoatIds = $derived.by<Set<number>>(() => {
    const boatLastStatus = new Map<number, number>();
    const boatHasCommit = new Set<number>();
    const chrono = this.events
      .slice()
      .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime());
    for (const e of chrono) {
      const id = e.boat?.boatListingId;
      if (id == null) continue;
      // InterestStatusChanged writes authoritative state.
      if (e.type === 42) {
        const md = e.metadata as Record<string, unknown> | undefined;
        const s = (md?.status ?? md?.newStatus) as unknown;
        const num = typeof s === 'number' ? s : typeof s === 'string' ? { Watching: 0, Pursuing: 1, Passed: 2, Dream: 3 }[s] ?? -1 : -1;
        if (num >= 0) boatLastStatus.set(id, num);
      }
      // Committing events imply pursuit regardless of explicit status.
      if (e.type === 60 || e.type === 70 || e.type === 71 || e.type === 72 || e.type === 90 || e.type === 91 || e.type === 80) {
        boatHasCommit.add(id);
      }
    }
    const result = new Set<number>();
    for (const [id, last] of boatLastStatus.entries()) {
      if (last === 1) result.add(id); // Pursuing
    }
    for (const id of boatHasCommit) {
      // A committing event wins unless the user explicitly Passed later.
      if (boatLastStatus.get(id) !== 2) result.add(id);
    }
    return result;
  });

  /** Distinct port labels — used for the Port Log view. */
  distinctPorts = $derived.by(() => {
    const names = new Set<string>();
    for (const e of this.events) {
      const name = e.location?.displayName ?? e.location?.marinaName ?? e.location?.city;
      if (name) names.add(name);
    }
    return names.size;
  });

  /** Number of distinct calendar days with at least one event (UTC). */
  daysAtSea = $derived.by(() => {
    const days = new Set<string>();
    for (const e of this.events) {
      days.add(e.timestamp.slice(0, 10));
    }
    return days.size;
  });

  /**
   * Interpolated sailboat position based on the current playback cursor.
   * This is the single source of truth that the globe marker subscribes to.
   */
  sailboatPosition = $derived.by<{ position: LatLng | null; bearing: number; reachedIndex: number; t: number }>(
    () => interpolateSailboatPosition(this.waypoints, this.playback.cursorMs, this.legKinds)
  );

  nearestPort = $derived(nearestPortName(this.waypoints, this.sailboatPosition.position));

  /**
   * Index of the most-recently-reached event in {@link chronological}. Floats
   * as the playback cursor moves; used by the event ribbon, Now-Showing
   * panel, and leg progress microcopy. Returns -1 when the cursor is before
   * any event (idle / parked with no data).
   */
  cursorEventIndex = $derived.by<number>(() => {
    const chrono = this.chronological;
    if (chrono.length === 0) return -1;
    const cursor = this.playback.cursorMs;
    if (!Number.isFinite(cursor)) return chrono.length - 1;
    let idx = 0;
    for (let i = 0; i < chrono.length; i++) {
      const ts = new Date(chrono[i].timestamp).getTime();
      if (ts <= cursor) idx = i;
      else break;
    }
    return idx;
  });

  /** The event the cursor is currently "on" (most recent reached). */
  eventAtCursor = $derived.by<JourneyEvent | null>(() => {
    const idx = this.cursorEventIndex;
    return idx >= 0 ? this.chronological[idx] : null;
  });

  /**
   * Progress through the current leg as a 0..1 fraction. 0 means the cursor
   * just crossed into this leg, 1 means it's about to enter the next one.
   */
  legProgress = $derived.by<number>(() => {
    const chrono = this.chronological;
    if (chrono.length < 2) return 0;
    const cursor = this.playback.cursorMs;
    if (!Number.isFinite(cursor)) return 1;
    const idx = this.cursorEventIndex;
    if (idx < 0 || idx >= chrono.length - 1) return 1;
    const fromMs = new Date(chrono[idx].timestamp).getTime();
    const toMs = new Date(chrono[idx + 1].timestamp).getTime();
    const span = Math.max(1, toMs - fromMs);
    return Math.max(0, Math.min(1, (cursor - fromMs) / span));
  });

  /**
   * The stage the user is "in" at the current playback cursor position.
   * During idle/paused state this mirrors {@link currentStage}. During
   * active playback it walks the reached-stage ladder forward as the cursor
   * crosses each stage's EnteredAt timestamp — this is what drives the
   * Stage Ceremony cutscene during autoplay replay.
   */
  playbackStage = $derived.by<JourneyStageCodeValue | null>(() => {
    if (this.stages.length === 0) return this.currentStage;
    const cursor = this.playback.cursorMs;
    if (!Number.isFinite(cursor)) return this.currentStage;
    const reached = this.stages
      .filter((s) => s.isReached && s.enteredAt != null)
      .sort((a, b) => new Date(a.enteredAt!).getTime() - new Date(b.enteredAt!).getTime());
    let active: JourneyStageCodeValue | null = null;
    for (const s of reached) {
      if (new Date(s.enteredAt!).getTime() <= cursor) {
        active = s.code;
      } else {
        break;
      }
    }
    return active ?? this.currentStage;
  });

  /** Events filtered by the active filter set for the Logbook view. */
  visibleEvents = $derived.by(() => {
    const { categories, types, boatIds, dateFrom, dateTo, text } = this.filters;
    const lcText = text.trim().toLowerCase();
    const fromMs = dateFrom ? new Date(dateFrom).getTime() : null;
    const toMs = dateTo ? new Date(dateTo).getTime() : null;

    return this.events.filter((e) => {
      if (categories.size > 0 && !categories.has(e.category)) return false;
      if (types.size > 0 && !types.has(e.type)) return false;
      if (boatIds.size > 0) {
        const bid = e.boat?.boatListingId;
        if (bid == null || !boatIds.has(bid)) return false;
      }
      if (fromMs != null && new Date(e.timestamp).getTime() < fromMs) return false;
      if (toMs != null && new Date(e.timestamp).getTime() > toMs) return false;
      if (lcText) {
        const hay =
          (e.title ?? '') + ' ' + (e.subtitle ?? '') + ' ' + (e.description ?? '') + ' ' + (e.boat?.title ?? '');
        if (!hay.toLowerCase().includes(lcText)) return false;
      }
      return true;
    });
  });


  /**
   * Primary bootstrap — uses the /summary endpoint which bundles events + stages
   * + milestones + insights + threads in a single round-trip. Falls back to
   * the paginated feed if summary fails.
   */
  /** Timestamp of the last successful load — used by revalidateIfStale. */
  lastFetchedAt = $state<number>(0);

  /**
   * Stale-while-revalidate: if the last fetch was more than STALE_MS ago,
   * kick off a background refresh. Called from the voyage page on mount
   * and on tab visibilitychange so boat views recorded in other tabs
   * surface without a hard reload.
   */
  async revalidateIfStale(staleMs = 30_000): Promise<void> {
    if (Date.now() - this.lastFetchedAt < staleMs) return;
    await this.load();
  }

  async load(): Promise<void> {
    this.loading = true;
    this.error = null;
    try {
      const sinceParam = this._dateRangePresetSince();
      const res = sinceParam ? null : await apiService.getJourneySummary();
      if (res && res.success && res.data) {
        this.events = (res.data.events ?? []).map(normalizeJourneyEvent);
        // stageCode arrives as the backend enum STRING ("Dreaming"); normalize
        // to the numeric JourneyStageCode the UI compares against, or every
        // thread chip renders "Unknown stage". Preserve null (no stage yet).
        this.threads = (res.data.threads ?? []).map((t) => ({
          ...t,
          stageCode: t.stageCode == null
            ? t.stageCode
            : (toJourneyStageCode(t.stageCode) as JourneyStageCodeValue)
        }));
        this.milestones = res.data.milestones ?? [];
        this.stages = (res.data.stages ?? []).map((s) => ({
          ...s,
          code: toJourneyStageCode(s.code) as JourneyStageCodeValue
        }));
        this.insights = res.data.insights ?? null;
        this.currentStage = toJourneyStageCode(res.data.currentStage);
        this.stageGate = res.data.stageGate ?? null;
        this.callouts = res.data.callouts ?? [];
        this.parkPlayback();
        this.lastFetchedAt = Date.now();
        return;
      }
      // Use paginated feed when a date preset is active, or as fallback if summary failed.
      const feed = await apiService.getJourney({ limit: 100, ...(sinceParam ? { since: sinceParam } : {}) });
      if (!feed.success || !feed.data) {
        this.error = feed.message || res?.message || 'Failed to load voyage timeline';
        return;
      }
      this.events = (feed.data.items ?? []).map(normalizeJourneyEvent);
      this.nextCursor = feed.data.nextCursor ?? null;
      this.parkPlayback();
      this.lastFetchedAt = Date.now();
    } catch (err) {
      log.error('Failed to load journey', err);
      this.error = err instanceof Error ? err.message : 'Unknown error';
    } finally {
      this.loading = false;
    }
  }

  async loadMore(): Promise<void> {
    if (!this.nextCursor || this.loadingMore) return;
    this.loadingMore = true;
    try {
      const res = await apiService.getJourney({ limit: 100, cursor: this.nextCursor });
      if (res.success && res.data) {
        // Append, then dedupe by id to defend against any overlap.
        const seen = new Set(this.events.map((e) => e.id));
        for (const item of res.data.items ?? []) {
          if (!seen.has(item.id)) {
            this.events.push(normalizeJourneyEvent(item));
            seen.add(item.id);
          }
        }
        this.nextCursor = res.data.nextCursor ?? null;
      }
    } catch (err) {
      log.error('Failed to load more journey events', err);
    } finally {
      this.loadingMore = false;
    }
  }

  setView(view: JourneyView): void {
    this.activeView = view;
    // Lazy-load dream boats the first time the Boats tab is selected,
    // since the merged view surfaces dream-boat matches too.
    if (view === 'boats' && this.dreamBoats.length === 0 && !this.dreamBoatsLoading) {
      void this.loadDreamBoats();
    }
  }

  /**
   * Load the user's favorited boat models, enrich them with recent matching
   * listings (DreamBoatListingMatched events already in the journey feed),
   * and expose as DreamBoatEntry objects for the Dream Boats view. Uses the
   * existing favorites-of-models endpoint on the boats API — no new backend
   * endpoint needed for v1.
   */
  async loadDreamBoats(): Promise<void> {
    if (this.dreamBoatsLoading) return;
    this.dreamBoatsLoading = true;
    try {
      const res = await apiService.get<{
        items: DreamBoatRawItem[];
        totalCount: number;
      }>('/api/favorites/models?page=1&pageSize=50');
      if (!res.success || !res.data) {
        this.dreamBoats = [];
        return;
      }
      // Pure pipeline: index recent DreamBoatListingMatched events by
      // make+model, then merge them onto the favorites list.
      const matchesByKey = indexDreamMatchesByKey(this.events);
      this.dreamBoats = buildDreamBoatEntries(res.data.items ?? [], matchesByKey);
    } catch (err) {
      log.error('Failed to load dream boats', err);
      this.dreamBoats = [];
    } finally {
      this.dreamBoatsLoading = false;
    }
  }

  selectEvent(id: string | null): void {
    this.selectedEventId = id;
  }

  selectThread(key: string | null): void {
    this.selectedThreadKey = key;
  }

  /**
   * Apply a playback state transition. The {@link createJourneyPlayback}
   * engine is the sole writer during normal play/pause/scrub flows; other
   * callers (live-event handler, data reload) use {@link parkPlayback}.
   */
  setPlaybackState(next: JourneyPlayback): void {
    this.playback = next;
  }

  /**
   * Park the cursor at +Infinity so the globe shows the final frame with no
   * active RAF loop. Used on data reload and right after a live event arrives.
   */
  parkPlayback(): void {
    this.playback = { kind: 'idle', cursorMs: Number.POSITIVE_INFINITY };
  }

  setPlaybackTargetDuration(ms: number): void {
    if (!Number.isFinite(ms) || ms <= 0) return;
    this.playbackTargetDurationMs = ms;
  }

  /**
   * Convenience: transition the cursor to `cursorMs` in scrubbing state. A
   * running playback RAF loop notices the non-playing kind on its next tick
   * and tears itself down.
   */
  scrubTo(cursorMs: number): void {
    this.playback = { kind: 'scrubbing', cursorMs };
  }

  setPlaybackSpeed(mult: number): void {
    if (!Number.isFinite(mult) || mult <= 0) return;
    this.playbackSpeed = mult;
    if (this.playback.kind === 'playing') {
      this.playback = { kind: 'playing', cursorMs: this.playback.cursorMs, speed: mult };
    }
  }

  _dateRangePresetSince(): string | null {
    if (this.dateRangePreset === 'all') return null;
    const days = this.dateRangePreset === '7d' ? 7 : 30;
    const d = new Date(Date.now() - days * 86_400_000);
    return d.toISOString();
  }

  async setDateRangePreset(preset: '7d' | '30d' | 'all'): Promise<void> {
    if (this.dateRangePreset === preset) return;
    this.dateRangePreset = preset;
    this.nextCursor = null;
    this.events = [];
    await this.load();
  }

  setFilters(next: Partial<JourneyFilters>): void {
    this.filters = {
      ...this.filters,
      ...next,
      categories: next.categories ?? this.filters.categories,
      types: next.types ?? this.filters.types,
      boatIds: next.boatIds ?? this.filters.boatIds
    };
  }

  /**
   * Detach SignalR live-event handlers. Idempotent — safe to call when no
   * subscription is currently attached.
   */
  unsubscribeFromLiveEvents(): void {
    if (!this.liveHandlersAttached) return;
    const connection = signalrService.notificationConnection;
    if (connection) {
      if (this.liveEventHandler) {
        connection.off(JourneyHubMethods.JourneyEventReceived, this.liveEventHandler);
      }
      if (this.liveMilestoneHandler) {
        connection.off(JourneyHubMethods.MilestoneUnlocked, this.liveMilestoneHandler);
      }
      if (this.liveStageHandler) {
        connection.off(JourneyHubMethods.StageAdvanced, this.liveStageHandler);
      }
    }
    this.liveEventHandler = null;
    this.liveMilestoneHandler = null;
    this.liveStageHandler = null;
    this.liveHandlersAttached = false;
  }

  reset(): void {
    this.unsubscribeFromLiveEvents();
    this.events = [];
    this.threads = [];
    this.milestones = [];
    this.stages = [];
    this.insights = null;
    this.currentStage = null;
    this.stageGate = null;
    this.callouts = [];
    this.parkPlayback();
    this.playbackTargetDurationMs = DEFAULT_PLAYBACK_DURATION_MS;
    this.playbackSpeed = 1;
    this.selectedEventId = null;
    this.selectedThreadKey = null;
    this.nextCursor = null;
    this.error = null;
    this.activeView = 'story';
  }

  /**
   * Subscribe to live voyage updates pushed from the backend via the existing
   * NotificationHub SignalR connection. Idempotent — calling twice is safe.
   */
  subscribeToLiveEvents(): void {
    if (this.liveHandlersAttached) return;
    const connection = signalrService.notificationConnection;
    if (!connection) {
      log.warn('Journey live subscription skipped: NotificationHub connection unavailable');
      return;
    }
    this.liveEventHandler = (evt: unknown) => {
      this.onLiveJourneyEvent(evt as JourneyEvent);
    };
    this.liveMilestoneHandler = (m: unknown) => {
      this.onLiveMilestoneUnlocked(m as JourneyMilestone);
    };
    this.liveStageHandler = (s: unknown) => {
      this.onLiveStageAdvanced(s as JourneyStage);
    };
    connection.on(JourneyHubMethods.JourneyEventReceived, this.liveEventHandler);
    connection.on(JourneyHubMethods.MilestoneUnlocked, this.liveMilestoneHandler);
    connection.on(JourneyHubMethods.StageAdvanced, this.liveStageHandler);
    this.liveHandlersAttached = true;
    log.info('Journey live subscription attached to NotificationHub');
  }

  /**
   * Called by the live SignalR subscription. Inserts the event in
   * sorted order and fires a splash animation on the globe.
   */
  onLiveJourneyEvent(event: JourneyEvent): void {
    if (!event?.id || this.events.some((e) => e.id === event.id)) return;
    const normalized = normalizeJourneyEvent(event);
    this.events = [normalized, ...this.events];
    this.lastLiveSplashEventId = normalized.id;
    // Advance the scrubber to "now" so the sailboat visibly sails to the new waypoint.
    this.parkPlayback();
    // Clear the splash id after the animation runs.
    setTimeout(() => {
      if (this.lastLiveSplashEventId === event.id) {
        this.lastLiveSplashEventId = null;
      }
    }, LIVE_SPLASH_DURATION_MS);
  }

  onLiveMilestoneUnlocked(milestone: JourneyMilestone): void {
    if (!milestone?.code) return;
    // Replace or insert the milestone.
    const idx = this.milestones.findIndex((m) => m.code === milestone.code);
    if (idx >= 0) {
      this.milestones = [
        ...this.milestones.slice(0, idx),
        { ...milestone, isUnlocked: true },
        ...this.milestones.slice(idx + 1)
      ];
    } else {
      this.milestones = [{ ...milestone, isUnlocked: true }, ...this.milestones];
    }
    toastStore.success(
      `Commendation earned: ${milestone.name}`,
      milestone.description || 'A new chapter in your voyage'
    );
  }

  onLiveStageAdvanced(stage: JourneyStage): void {
    if (stage?.code == null) return;
    // stage.code arrives as the enum string over SignalR — normalize before
    // assigning/comparing, or currentStage becomes a string and every numeric
    // stage comparison downstream silently breaks.
    const code = toJourneyStageCode(stage.code) as JourneyStageCodeValue;
    this.currentStage = code;
    // Mark the stage as reached/active in the ladder.
    this.stages = this.stages.map((s) =>
      s.code === code ? { ...s, isActive: true, isReached: true, enteredAt: stage.enteredAt } : { ...s, isActive: false }
    );
    toastStore.info(
      `Course advanced: ${stage.name}`,
      stage.description || 'Your voyage has entered a new stage'
    );
  }
}

export const journeyStore = new JourneyStore();
