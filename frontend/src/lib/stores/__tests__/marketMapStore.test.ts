import { vi, describe, it, expect, beforeEach } from 'vitest';

// Mock apiService — must be before importing the store. Only the methods the
// three in-scope loaders call are listed; the store's surface is the source of
// truth (see marketMapStore.svelte.ts).
vi.mock('$lib/services/apiService', () => {
  const mockApiService = {
    getMarketMapSegments: vi.fn(),
    getFavoriteMarketOutliers: vi.fn(),
  };
  return { apiService: mockApiService };
});

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
}));

import { marketMapStore } from '../marketMapStore.svelte';
import { apiService } from '$lib/services/apiService';
import type { MarketSegmentSummary, SegmentBoat } from '$lib/types/marketMap';
import type { PagedResult } from '$lib/types/common';

const mockedApi = vi.mocked(apiService);

function resetStore(): void {
  marketMapStore.reset();
  vi.clearAllMocks();
}

// A controllable promise so we can assert mid-flight (loading) state and the
// isLoadingAny aggregate flag while a request is in flight.
function deferred<T>(): { promise: Promise<T>; resolve: (v: T) => void } {
  let resolve!: (v: T) => void;
  const promise = new Promise<T>((r) => { resolve = r; });
  return { promise, resolve };
}

function segment(overrides: Partial<MarketSegmentSummary> = {}): MarketSegmentSummary {
  return {
    id: 'seg-1',
    label: 'Bluewater Cruiser',
    description: 'Coastal cruisers',
    boatCount: 42,
    coherenceScore: 0.87,
    silhouetteScore: 0.72,
    algorithmUsed: 'KMeans',
    centroidPriceP10: 50000,
    centroidPriceP50: 75000,
    centroidPriceP90: 110000,
    averageLength: 38,
    marketCategory: 'cruiser',
    keyThemes: ['bluewater', 'liveaboard'],
    samplePoints: [],
    lastComputedAt: '2026-01-01T00:00:00Z',
    ...overrides,
  };
}

function segmentPaged(items: MarketSegmentSummary[], totalCount = items.length): PagedResult<MarketSegmentSummary> {
  return { items, totalCount, page: 1, pageSize: 25, totalPages: 1, hasMore: false };
}

function boat(overrides: Partial<SegmentBoat> = {}): SegmentBoat {
  return {
    boatListingId: 100,
    title: '38ft Cruiser',
    make: 'Beneteau',
    model: 'Oceanis 38',
    year: 2010,
    price: 72000,
    lengthFt: 38,
    city: 'San Diego',
    state: 'CA',
    latitude: 32.7,
    longitude: -117.2,
    imageUrl: null,
    sourceUrl: null,
    similarityScore: 0.91,
    priceResidual: -1500,
    isRepresentative: true,
    ...overrides,
  };
}

describe('marketMapStore', () => {
  beforeEach(resetStore);

  describe('initial state', () => {
    it('starts empty, error-free, and not loading', () => {
      expect(marketMapStore.segments).toEqual([]);
      expect(marketMapStore.segmentsTotalCount).toBe(0);
      expect(marketMapStore.favoriteOutliers).toEqual([]);
      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.isLoadingAny).toBe(false);
    });
  });

  describe('loadSegments(query, signal)', () => {
    it('populates segments, segmentsTotalCount, and lastFetch on success', async () => {
      const items = [segment({ id: 'seg-1' }), segment({ id: 'seg-2', label: 'Day Sailer' })];
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: true, data: segmentPaged(items) });

      await marketMapStore.loadSegments();

      expect(marketMapStore.segments).toHaveLength(2);
      expect(marketMapStore.segments[0].id).toBe('seg-1');
      expect(marketMapStore.segments[1].id).toBe('seg-2');
      expect(marketMapStore.segmentsTotalCount).toBe(2);
      expect(marketMapStore.lastFetch).toBeInstanceOf(Date);
      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.loading.segments).toBe(false);
    });

    it('uses the server totalCount rather than the page length', async () => {
      const items = Array.from({ length: 25 }, (_, i) => segment({ id: `seg-${i}` }));
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({
        success: true,
        data: { items, totalCount: 60, page: 1, pageSize: 25, totalPages: 3 },
      });

      await marketMapStore.loadSegments();

      expect(marketMapStore.segments).toHaveLength(25);
      expect(marketMapStore.segmentsTotalCount).toBe(60);
    });

    it('defaults segmentsTotalCount to the page length when the response omits it', async () => {
      const items = [segment({ id: 'seg-1' }), segment({ id: 'seg-2' })];
      // A payload missing the optional totalCount field.
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({
        success: true,
        data: { items, page: 1, pageSize: 25, totalPages: 1, hasMore: false } as PagedResult<MarketSegmentSummary>,
      });

      await marketMapStore.loadSegments();

      expect(marketMapStore.segmentsTotalCount).toBe(2);
    });

    it('sets error to the API error on a failed response, leaving segments untouched', async () => {
      // Seed existing data to prove a failure does not wipe it.
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: true, data: segmentPaged([segment()]) });
      await marketMapStore.loadSegments();
      expect(marketMapStore.segments).toHaveLength(1);

      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: false, error: 'boom' });
      await marketMapStore.loadSegments();

      expect(marketMapStore.error).toBe('boom');
      expect(marketMapStore.segments).toHaveLength(1); // untouched by the failed call
      expect(marketMapStore.loading.segments).toBe(false);
    });

    it('surfaces the thrown message on a rejected promise, leaving segments untouched', async () => {
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: true, data: segmentPaged([segment()]) });
      await marketMapStore.loadSegments();

      mockedApi.getMarketMapSegments.mockRejectedValueOnce(new Error('socket hang up'));
      await marketMapStore.loadSegments();

      expect(marketMapStore.error).toBe('socket hang up');
      expect(marketMapStore.segments).toHaveLength(1); // untouched
    });

    it('keeps error null when passed an already-aborted signal (success response)', async () => {
      const aborted = AbortSignal.abort();
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: true, data: segmentPaged([segment()]) });

      await marketMapStore.loadSegments({}, aborted);

      // An aborted request must not surface as a user-visible error, and it
      // must not have populated state from the response.
      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.segments).toEqual([]);
      // The finally block skips its reset on abort, so the slice stays flagged.
      expect(marketMapStore.loading.segments).toBe(true);
    });

    it('keeps error null when passed an already-aborted signal (failed response)', async () => {
      const aborted = AbortSignal.abort();
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: false, error: 'boom' });

      await marketMapStore.loadSegments({}, aborted);

      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.segments).toEqual([]);
    });

    it('forwards the search query to the API', async () => {
      mockedApi.getMarketMapSegments.mockResolvedValueOnce({ success: true, data: segmentPaged([]) });
      const query = { searchTerm: 'cruiser', marketCategory: 'cruiser', page: 2, pageSize: 10 };
      await marketMapStore.loadSegments(query);
      expect(mockedApi.getMarketMapSegments).toHaveBeenCalledWith(query);
    });
  });

  describe('loadFavoriteOutliers(limit, signal)', () => {
    it('populates favoriteOutliers on success', async () => {
      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({
        success: true,
        data: [boat(), boat({ boatListingId: 102 })],
      });

      await marketMapStore.loadFavoriteOutliers();

      expect(marketMapStore.favoriteOutliers).toHaveLength(2);
      expect(marketMapStore.favoriteOutliers[0].boatListingId).toBe(100);
      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.loading.favoriteOutliers).toBe(false);
    });

    it('defaults to a limit of 3 when no limit is passed', async () => {
      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({ success: true, data: [] });
      await marketMapStore.loadFavoriteOutliers();
      expect(mockedApi.getFavoriteMarketOutliers).toHaveBeenCalledWith(3);
    });

    it('passes a custom limit through to the API', async () => {
      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({ success: true, data: [] });
      await marketMapStore.loadFavoriteOutliers(9);
      expect(mockedApi.getFavoriteMarketOutliers).toHaveBeenCalledWith(9);
    });

    it('leaves favoriteOutliers untouched and error-free on a failed response (silent catch)', async () => {
      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({ success: true, data: [boat()] });
      await marketMapStore.loadFavoriteOutliers();
      expect(marketMapStore.favoriteOutliers).toHaveLength(1);

      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({ success: false, error: 'nope' });
      await marketMapStore.loadFavoriteOutliers();

      expect(marketMapStore.favoriteOutliers).toHaveLength(1); // untouched
      expect(marketMapStore.error).toBeNull(); // silent catch does not set error
    });

    it('leaves favoriteOutliers untouched and error-free on a rejected promise', async () => {
      mockedApi.getFavoriteMarketOutliers.mockRejectedValueOnce(new Error('net'));
      await marketMapStore.loadFavoriteOutliers();
      expect(marketMapStore.favoriteOutliers).toEqual([]);
      expect(marketMapStore.error).toBeNull();
    });

    it('keeps error null and leaves favorites untouched on an already-aborted signal', async () => {
      const aborted = AbortSignal.abort();
      mockedApi.getFavoriteMarketOutliers.mockResolvedValueOnce({ success: true, data: [boat()] });

      await marketMapStore.loadFavoriteOutliers(3, aborted);

      expect(marketMapStore.error).toBeNull();
      expect(marketMapStore.favoriteOutliers).toEqual([]);
      expect(marketMapStore.loading.favoriteOutliers).toBe(true); // finally skips reset on abort
    });
  });

  describe('isLoadingAny', () => {
    it('is false when no slice is loading', () => {
      expect(marketMapStore.isLoadingAny).toBe(false);
    });

    it('is true while loadSegments is in flight and false once it resolves', async () => {
      const d = deferred<{ success: true; data: PagedResult<MarketSegmentSummary> }>();
      mockedApi.getMarketMapSegments.mockReturnValue(d.promise);
      const p = marketMapStore.loadSegments();

      expect(marketMapStore.loading.segments).toBe(true);
      expect(marketMapStore.isLoadingAny).toBe(true);

      d.resolve({ success: true, data: segmentPaged([]) });
      await p;

      expect(marketMapStore.loading.segments).toBe(false);
      expect(marketMapStore.isLoadingAny).toBe(false);
    });

    it('reflects ANY slice being in flight (a different loader also flips it true)', async () => {
      const d = deferred<{ success: true; data: SegmentBoat[] }>();
      mockedApi.getFavoriteMarketOutliers.mockReturnValue(d.promise);
      const p = marketMapStore.loadFavoriteOutliers();

      expect(marketMapStore.loading.favoriteOutliers).toBe(true);
      expect(marketMapStore.loading.segments).toBe(false);
      expect(marketMapStore.isLoadingAny).toBe(true); // aggregate is any-slice, not segments-only

      d.resolve({ success: true, data: [] });
      await p;

      expect(marketMapStore.isLoadingAny).toBe(false);
    });
  });
});
