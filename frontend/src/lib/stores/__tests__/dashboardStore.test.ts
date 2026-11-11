import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
import { apiService } from '$lib/services/apiService';
import type { SavedSearchDto, AlertSubscription } from '$lib/services/apiService';
import { favoritesStore } from '$lib/stores/favoritesStore.svelte';
import { dashboardStore } from '$lib/stores/dashboardStore.svelte';
import type { RecommendationDto, RecentlyViewedBoatDto } from '$lib/types/dashboard';

/**
 * Unit tests for the dashboardStore 30s-TTL fan-out + invalidate guard.
 *
 * The store collapses six per-widget apiService calls into ONE Promise.allSettled
 * fan-out guarded by a 30_000ms TTL (DASHBOARD_LOAD_TTL_MS). A second load()
 * inside that window short-circuits (no refetch); load({ force: true }) or
 * invalidate() bypass the guard. The TTL guard at :176 is the exact code path
 * that regresses silently if a future edit drops it, so we pin it with fake
 * timers (vi.useFakeTimers) and assert apiService call counts.
 *
 * apiService and favoritesStore are mocked at the module boundary; every
 * method the store's fan-out depends on is a controllable vi.fn. Because the
 * vitest config sets mockReset: true, mock return values are wiped between
 * tests and re-applied in beforeEach (see the dashboard page test for the same
 * pattern).
 */
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getSavedSearches: vi.fn(),
    getAlertSubscriptions: vi.fn(),
    getRecommendations: vi.fn(),
    getRecentViews: vi.fn(),
  },
}));

vi.mock('$lib/stores/favoritesStore.svelte', () => ({
  favoritesStore: {
    load: vi.fn(async () => undefined),
  },
}));

const ok = (data: unknown) => ({ success: true, data });
const emptyPage = { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0, hasMore: false };
type Mockable = { mockResolvedValue: (v: unknown) => unknown; mockRejectedValue: (e: unknown) => unknown; mock: { calls: unknown[] } };

/**
 * Default-resolve every method the fan-out touches. Re-applied in beforeEach
 * because mockReset: true wipes the top-level factory defaults between tests.
 */
function seedSuccess() {
  (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok(emptyPage));
  (apiService.getAlertSubscriptions as unknown as Mockable).mockResolvedValue(ok(emptyPage));
  (apiService.getRecommendations as unknown as Mockable).mockResolvedValue(ok([]));
  (apiService.getRecentViews as unknown as Mockable).mockResolvedValue(ok([]));
}

/** Count of the four dashboard GETs + the favorites sub-load for this test. */
function fanOutCallCounts() {
  const calls = (m: unknown) => (m as Mockable).mock.calls.length;
  return {
    saved: calls(apiService.getSavedSearches),
    alerts: calls(apiService.getAlertSubscriptions),
    recs: calls(apiService.getRecommendations),
    recent: calls(apiService.getRecentViews),
    favorites: calls(favoritesStore.load),
  };
}

const savedSearch = (id: number, name: string): SavedSearchDto =>
  ({ id, name, criteria: '', resultCount: 0 } as never);
const alert = (id: number, extra: Partial<AlertSubscription> = {}): AlertSubscription =>
  ({ id, kind: 'price', isActive: true, createdAtUtc: '2026-01-01T00:00:00Z', ...extra } as never);
const rec = (id: number): RecommendationDto =>
  ({ boatId: id, matchScore: 0.9, reasons: ['reason'], source: 'src' } as never);
const recentView = (id: number): RecentlyViewedBoatDto =>
  ({ id, boatListingId: id, price: 100, viewedAt: '2026-01-01T00:00:00Z' } as never);

describe('dashboardStore', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    dashboardStore.reset();
    vi.clearAllMocks();
    seedSuccess();
  });

  afterEach(() => {
    vi.useRealTimers();
    dashboardStore.reset();
  });

  // ---------------------------------------------------------------------
  // TTL fan-out guard — the four cases the ticket calls out explicitly.
  // ---------------------------------------------------------------------
  describe('30s TTL fan-out guard', () => {
    it('two load() calls within the window fire the fan-out only once', async () => {
      await dashboardStore.load();
      expect(dashboardStore.lastLoadedAt).not.toBeNull();
      const first = fanOutCallCounts();
      expect(first.saved).toBe(1);
      expect(first.favorites).toBe(1);

      // Same fake clock -> now - lastLoadedAt == 0 < 30_000 -> short-circuit.
      await dashboardStore.load();
      const second = fanOutCallCounts();
      expect(second.saved).toBe(1);
      expect(second.alerts).toBe(1);
      expect(second.recs).toBe(1);
      expect(second.recent).toBe(1);
      expect(second.favorites).toBe(1);
    });

    it('load({ force: true }) bypasses the TTL and refetches within the window', async () => {
      await dashboardStore.load();
      expect(fanOutCallCounts().saved).toBe(1);

      await dashboardStore.load({ force: true });
      expect(fanOutCallCounts().saved).toBe(2);
      expect(fanOutCallCounts().favorites).toBe(2);
    });

    it('invalidate() followed by load() refetches within the window', async () => {
      await dashboardStore.load();
      expect(dashboardStore.lastLoadedAt).not.toBeNull();

      dashboardStore.invalidate();
      expect(dashboardStore.lastLoadedAt).toBeNull();

      // No force, no clock advance — invalidate() alone must force a refetch.
      await dashboardStore.load();
      expect(fanOutCallCounts().saved).toBe(2);
      expect(dashboardStore.lastLoadedAt).not.toBeNull();
    });

    it('after the 30_000ms window expires, a plain load() refetches', async () => {
      await dashboardStore.load();
      const base = fanOutCallCounts();
      expect(base.saved).toBe(1);

      // 30_001ms strictly past the TTL boundary.
      vi.advanceTimersByTime(30_001);
      await dashboardStore.load();

      const after = fanOutCallCounts();
      expect(after.saved).toBe(2);
      expect(after.favorites).toBe(2);
    });

    it('concurrent loads inside the same tick coalesce onto one in-flight call', async () => {
      // Two loads kicked off before the first settles must share the in-flight
      // promise (the inflightLoad guard), so the fan-out fires exactly once.
      const p1 = dashboardStore.load();
      const p2 = dashboardStore.load();
      await Promise.all([p1, p2]);

      expect(fanOutCallCounts().saved).toBe(1);
      expect(fanOutCallCounts().favorites).toBe(1);
    });
  });

  // ---------------------------------------------------------------------
  // Data population from the fan-out.
  // ---------------------------------------------------------------------
  describe('load() populates store state from the fan-out', () => {
    it('stores saved searches, alert subscriptions, recommendations and recent views', async () => {
      const searches = [savedSearch(1, 'Beneteau'), savedSearch(2, 'Jeanneau')];
      const alerts = [alert(11), alert(12)];
      const recommendations = [rec(21), rec(22), rec(23)];
      const recent = [recentView(31), recentView(32)];

      (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok({ items: searches, totalCount: 2, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      (apiService.getAlertSubscriptions as unknown as Mockable).mockResolvedValue(ok({ items: alerts, totalCount: 2, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      (apiService.getRecommendations as unknown as Mockable).mockResolvedValue(ok(recommendations));
      (apiService.getRecentViews as unknown as Mockable).mockResolvedValue(ok(recent));

      await dashboardStore.load();

      expect(dashboardStore.savedSearches).toHaveLength(2);
      expect(dashboardStore.savedSearches[0].id).toBe(1);
      expect(dashboardStore.alertSubscriptions).toHaveLength(2);
      expect(dashboardStore.alertSubscriptions[0].id).toBe(11);
      expect(dashboardStore.recommendations).toHaveLength(3);
      expect(dashboardStore.recentViews).toHaveLength(2);
      expect(dashboardStore.recentViews[0].boatListingId).toBe(31);
      expect(dashboardStore.partialLoadError).toBeNull();
    });

    it('passes the requested recentViewsLimit through to getRecentViews', async () => {
      await dashboardStore.load({ recentViewsLimit: 7 });
      expect(apiService.getRecentViews).toHaveBeenCalledWith(7);

      dashboardStore.reset();
      seedSuccess();
      await dashboardStore.load();
      expect(apiService.getRecentViews).toHaveBeenCalledWith(5);
    });
  });

  // ---------------------------------------------------------------------
  // Partial-load error tiers.
  // ---------------------------------------------------------------------
  describe('partial-load error handling', () => {
    it('sets the "some sections unavailable" banner when a subset of the fan-out rejects', async () => {
      (apiService.getRecommendations as unknown as Mockable).mockRejectedValue(new Error('recs down'));
      await dashboardStore.load();

      expect(dashboardStore.partialLoadError).toBe(
        'Some dashboard data failed to load. 1 section(s) unavailable.'
      );
      // The sections that still succeeded are populated.
      expect(dashboardStore.savedSearches).toEqual([]);
      expect(dashboardStore.recommendations).toEqual([]);
    });

    it('sets the all-failed banner when every section rejects', async () => {
      (apiService.getSavedSearches as unknown as Mockable).mockRejectedValue(new Error('a'));
      (apiService.getAlertSubscriptions as unknown as Mockable).mockRejectedValue(new Error('b'));
      (apiService.getRecommendations as unknown as Mockable).mockRejectedValue(new Error('c'));
      (apiService.getRecentViews as unknown as Mockable).mockRejectedValue(new Error('d'));
      (favoritesStore.load as unknown as Mockable).mockRejectedValue(new Error('e'));

      await dashboardStore.load();
      expect(dashboardStore.partialLoadError).toBe(
        'Failed to load dashboard data. Please try again later.'
      );
    });

    it('clearPartialLoadError() clears the banner', async () => {
      (apiService.getRecommendations as unknown as Mockable).mockRejectedValue(new Error('down'));
      await dashboardStore.load();
      expect(dashboardStore.partialLoadError).not.toBeNull();

      dashboardStore.clearPartialLoadError();
      expect(dashboardStore.partialLoadError).toBeNull();
    });

    it('an all-success load leaves the banner null', async () => {
      await dashboardStore.load();
      expect(dashboardStore.partialLoadError).toBeNull();
    });
  });

  // ---------------------------------------------------------------------
  // Local CRUD (sync, no refetch).
  // ---------------------------------------------------------------------
  describe('saved searches local CRUD', () => {
    it('upsertSavedSearch updates an existing search in place', async () => {
      (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok({ items: [savedSearch(1, 'A')], totalCount: 1, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();

      dashboardStore.upsertSavedSearch({ id: 1, name: 'A-renamed' } as never);
      expect(dashboardStore.savedSearches).toHaveLength(1);
      expect(dashboardStore.savedSearches[0].name).toBe('A-renamed');
    });

    it('upsertSavedSearch prepends a search with an unseen id', async () => {
      (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok({ items: [savedSearch(1, 'Existing')], totalCount: 1, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();

      dashboardStore.upsertSavedSearch({ id: 2, name: 'New' } as never);
      expect(dashboardStore.savedSearches).toHaveLength(2);
      expect(dashboardStore.savedSearches[0].id).toBe(2);
      expect(dashboardStore.savedSearches[1].id).toBe(1);
    });

    it('removeSavedSearch drops the search with that id', async () => {
      (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok({ items: [savedSearch(1, 'A'), savedSearch(2, 'B')], totalCount: 2, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();

      dashboardStore.removeSavedSearch(1);
      expect(dashboardStore.savedSearches).toHaveLength(1);
      expect(dashboardStore.savedSearches[0].id).toBe(2);
    });
  });

  describe('alert subscription local CRUD', () => {
    it('patchAlertSubscription merges the patch into the matching alert', async () => {
      (apiService.getAlertSubscriptions as unknown as Mockable).mockResolvedValue(ok({ items: [alert(1), alert(2)], totalCount: 2, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();

      dashboardStore.patchAlertSubscription(1, { isActive: false, pausedUntil: '2026-05-01T00:00:00Z' } as never);
      const updated = dashboardStore.alertSubscriptions.find((a) => a.id === 1)!;
      expect(updated.isActive).toBe(false);
      expect(updated.pausedUntil).toBe('2026-05-01T00:00:00Z');
      // Untouched alert keeps its original state.
      expect(dashboardStore.alertSubscriptions.find((a) => a.id === 2)!.isActive).toBe(true);
    });

    it('removeAlertSubscription drops the alert with that id', async () => {
      (apiService.getAlertSubscriptions as unknown as Mockable).mockResolvedValue(ok({ items: [alert(1), alert(2), alert(3)], totalCount: 3, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();

      dashboardStore.removeAlertSubscription(2);
      expect(dashboardStore.alertSubscriptions.map((a) => a.id)).toEqual([1, 3]);
    });
  });

  // ---------------------------------------------------------------------
  // reset() returns the store to its initial (pre-load) state.
  // ---------------------------------------------------------------------
  describe('reset()', () => {
    it('clears populated state back to initial', async () => {
      (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(ok({ items: [savedSearch(1, 'A')], totalCount: 1, page: 1, pageSize: 20, totalPages: 1, hasMore: false }));
      await dashboardStore.load();
      expect(dashboardStore.savedSearches).toHaveLength(1);
      expect(dashboardStore.lastLoadedAt).not.toBeNull();

      dashboardStore.reset();
      expect(dashboardStore.savedSearches).toEqual([]);
      expect(dashboardStore.alertSubscriptions).toEqual([]);
      expect(dashboardStore.recommendations).toEqual([]);
      expect(dashboardStore.recentViews).toEqual([]);
      expect(dashboardStore.lastLoadedAt).toBeNull();
    });
  });
});
