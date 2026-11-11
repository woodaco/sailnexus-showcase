/**
 * Dashboard store — single canonical entry point for the /app/dashboard
 * data fan-out.
 *
 * Previously every dashboard widget called apiService directly from its
 * own onMount, which (combined with parallel mounts from AppNavbar's
 * UserMenu and the dashboard page itself) produced the duplicate-call
 * storm catalogued in T-0106:
 *
 *   2× /api/dashboard
 *   2× /api/dashboard/analytics
 *   2× /api/dashboard/recent-views
 *   2× /api/dashboard/activity
 *   2× /api/saved-searches
 *   2× /api/alert-subscriptions
 *
 * This store collapses all six into ONE fan-out per 30s TTL window
 * (via the in-flight cache + lastLoadedAt guard) and exposes the
 * resolved data as reactive $state. The apiService layer also runs a
 * 5s GET dedupe cache so non-dashboard consumers of the same endpoints
 * (UserMenu, SavedSearchesSidebar) automatically share the response.
 *
 * Invalidation: writes against any of the underlying endpoints (delete
 * saved search, pause/resume alert, etc.) call into apiService which
 * invalidates its short-TTL cache. The longer-lived 30s store-level
 * cache also clears via `invalidate()` whenever a widget knows it
 * mutated server state — see `invalidateSavedSearches()` etc.
 */
import { apiService, type AlertSubscription, type SavedSearchDto } from '../services/apiService';
import { logger } from '../utils/logger';
import type {
  RecentlyViewedBoatDto,
  RecommendationDto,
} from '../types/dashboard';
import { favoritesStore } from './favoritesStore.svelte';

const log = logger.scoped('DashboardStore');

/**
 * TTL window for the dashboard data fan-out. Re-entrant calls within
 * the window short-circuit; concurrent calls share the in-flight
 * promise.
 */
const DASHBOARD_LOAD_TTL_MS = 30_000;

interface DashboardState {
  savedSearches: SavedSearchDto[];
  alertSubscriptions: AlertSubscription[];
  recentViews: RecentlyViewedBoatDto[];
  recommendations: RecommendationDto[];
  loading: boolean;
  recentViewsLoading: boolean;
  partialLoadError: string | null;
  lastLoadedAt: number | null;
}

const initialState: DashboardState = {
  savedSearches: [],
  alertSubscriptions: [],
  recentViews: [],
  recommendations: [],
  loading: false,
  recentViewsLoading: false,
  partialLoadError: null,
  lastLoadedAt: null,
};

export interface DashboardLoadOptions {
  /** Bypass the TTL guard — call after a mutation that needs a fresh view. */
  force?: boolean;
  /** Recent-views limit (default 5). */
  recentViewsLimit?: number;
  /** Favorites max page size (default 8 — the dashboard widget showroom). */
  favoritesPageSize?: number;
}

function createDashboardStore() {
  let state = $state<DashboardState>({ ...initialState });
  let inflightLoad: Promise<void> | null = null;

  async function loadInner(options: DashboardLoadOptions): Promise<void> {
    const recentViewsLimit = options.recentViewsLimit ?? 5;
    const favoritesPageSize = options.favoritesPageSize ?? 8;

    state.loading = true;
    state.recentViewsLoading = true;
    state.partialLoadError = null;

    try {
      // One fan-out, five settled promises. The last (favorites) routes
      // through favoritesStore which has its own 30s TTL + in-flight
      // coalescing so it only fires GET /api/favorites + GET
      // /api/favorites/models once per window even when other panels
      // (UserMenu) trigger it in parallel.
      //
      // The old /api/dashboard, /api/dashboard/analytics, and
      // /api/dashboard/activity calls were removed — they fetched ~9 extra
      // EF-backed sub-queries per load whose results were never rendered
      // (the activity timeline was replaced by VoyagePreviewCard, and the
      // aggregate dashboard/analytics payloads duplicated the per-widget
      // fetches below).
      const [
        savedSearches,
        alertSubs,
        recommendations,
        recentViews,
        _favoritesLoad,
      ] = await Promise.allSettled([
        apiService.getSavedSearches(),
        apiService.getAlertSubscriptions(),
        apiService.getRecommendations(),
        apiService.getRecentViews(recentViewsLimit),
        // Build the options object explicitly so `force: undefined` doesn't
        // leak into the call signature — keeps test deep-equality matchers
        // happy and matches the prior dashboard call shape.
        favoritesStore.load(
          options.force === true
            ? { pageSize: favoritesPageSize, force: true }
            : { pageSize: favoritesPageSize },
        ),
      ]);

      if (savedSearches.status === 'fulfilled' && savedSearches.value.success) {
        state.savedSearches = savedSearches.value.data?.items ?? [];
      }

      if (alertSubs.status === 'fulfilled' && alertSubs.value.success) {
        state.alertSubscriptions = alertSubs.value.data?.items ?? [];
      }

      if (recommendations.status === 'fulfilled' && recommendations.value.success) {
        state.recommendations = (recommendations.value.data ?? []) as unknown as RecommendationDto[];
      }

      if (recentViews.status === 'fulfilled' && recentViews.value.success) {
        state.recentViews = recentViews.value.data ?? [];
      } else if (recentViews.status === 'rejected') {
        log.error('Recent views failed', recentViews.reason);
        state.recentViews = [];
      }

      const results = [savedSearches, alertSubs, recommendations, recentViews, _favoritesLoad];
      const failed = results.filter((r) => r.status === 'rejected');
      if (failed.length > 0 && failed.length < results.length) {
        state.partialLoadError = `Some dashboard data failed to load. ${failed.length} section(s) unavailable.`;
      } else if (failed.length === results.length) {
        state.partialLoadError = 'Failed to load dashboard data. Please try again later.';
      }

      state.lastLoadedAt = Date.now();
    } finally {
      state.loading = false;
      state.recentViewsLoading = false;
    }
  }

  return {
    get savedSearches() { return state.savedSearches; },
    get alertSubscriptions() { return state.alertSubscriptions; },
    get recentViews() { return state.recentViews; },
    get recommendations() { return state.recommendations; },
    get loading() { return state.loading; },
    get recentViewsLoading() { return state.recentViewsLoading; },
    get partialLoadError() { return state.partialLoadError; },
    get lastLoadedAt() { return state.lastLoadedAt; },

    /**
     * Load (or re-use cached) dashboard data. Re-entrant: concurrent
     * callers share the same in-flight promise; subsequent calls inside
     * DASHBOARD_LOAD_TTL_MS short-circuit. Pass `{ force: true }` to
     * bypass the TTL after a mutation.
     */
    async load(options: DashboardLoadOptions = {}): Promise<void> {
      const force = options.force === true;
      const now = Date.now();
      if (!force && state.lastLoadedAt !== null && now - state.lastLoadedAt < DASHBOARD_LOAD_TTL_MS) {
        return;
      }
      if (inflightLoad) return inflightLoad;

      inflightLoad = (async () => {
        try {
          await loadInner(options);
        } finally {
          inflightLoad = null;
        }
      })();
      return inflightLoad;
    },

    /** Force the next load() to refetch immediately. */
    invalidate(): void {
      state.lastLoadedAt = null;
    },

    /** Patch a saved-search in local state after an inline edit. */
    upsertSavedSearch(updated: SavedSearchDto): void {
      const idx = state.savedSearches.findIndex((s) => s.id === updated.id);
      if (idx >= 0) {
        state.savedSearches[idx] = updated;
      } else {
        state.savedSearches = [updated, ...state.savedSearches];
      }
    },

    /** Drop a saved search from local state after a delete. */
    removeSavedSearch(id: number): void {
      state.savedSearches = state.savedSearches.filter((s) => s.id !== id);
    },

    /** Patch an alert subscription's isActive flag locally. */
    patchAlertSubscription(id: number, patch: Partial<AlertSubscription>): void {
      state.alertSubscriptions = state.alertSubscriptions.map((a) =>
        a.id === id ? { ...a, ...patch } : a,
      );
    },

    /** Drop an alert subscription from local state after a delete. */
    removeAlertSubscription(id: number): void {
      state.alertSubscriptions = state.alertSubscriptions.filter((a) => a.id !== id);
    },

    /** Dismiss the partial-load banner. */
    clearPartialLoadError(): void {
      state.partialLoadError = null;
    },

    /** Reset to initial state on logout. */
    reset(): void {
      state = { ...initialState };
      inflightLoad = null;
    },
  };
}

export const dashboardStore = createDashboardStore();
export type DashboardStore = typeof dashboardStore;
