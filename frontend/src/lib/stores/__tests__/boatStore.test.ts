import type { BoatListing, Boat } from '../../types/boat';

// Mocks
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getPaged: vi.fn(),
    searchBoatListings: vi.fn(),
    getBoatListing: vi.fn(),
    searchBoats: vi.fn(),
    getBoat: vi.fn(),
    getFavorites: vi.fn(),
    addToFavorites: vi.fn(),
    removeFromFavorites: vi.fn(),
    getDealAnalysis: vi.fn(),
    getSimilarBoats: vi.fn(),
    getPriceHistory: vi.fn(),
    getFavoriteBoatModels: vi.fn(),
    addBoatModelToFavorites: vi.fn(),
    removeBoatModelFromFavorites: vi.fn(),
  },
  extractResponseData: vi.fn((r: any) => {
    // Mirror the real extractResponseData: if the data payload is the
    // C# ApiResponse<T> wrapper (i.e. has a `Data` field), return the inner
    // Data; otherwise return the payload as-is.
    if (!r?.success || !r?.data) return null;
    const payload = r.data;
    if (payload && payload.Data !== undefined) return payload.Data;
    return payload;
  }),
}));

vi.mock('$lib/stores/authStore.svelte', () => {
  let _user: any = null;
  return {
    authStore: {
      get user() { return _user; },
      set user(v: any) { _user = v; },
      get token() { return null; },
      get isAuthenticated() { return false; },
      isAdmin: () => false,
      isPro: false,
    },
  };
});

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/stores/appStore.svelte', () => ({
  appStore: { setLoading: vi.fn(), setView: vi.fn() },
}));

// Imports (after mocks)
import { boatStore } from '../boatStore.svelte';
import { apiService } from '$lib/services/apiService';
import { authStore } from '$lib/stores/authStore.svelte';
import { notifications } from '$lib/stores/toastStore.svelte';

// Helpers
function makeBoatListing(overrides: Partial<BoatListing> = {}): BoatListing {
  return {
    id: 1,
    price: 50000,
    dealScore: 7,
    imageCount: 2,
    hasPriceReduction: false,
    lastUpdatedDate: '2025-01-01',
    imageUrls: [],
    createdAt: '2025-01-01',
    updatedAt: '2025-01-01',
    make: 'Beneteau',
    model: 'Oceanis 40',
    year: 2015,
    ...overrides,
  } as BoatListing;
}

function makeBoat(overrides: Partial<Boat> = {}): Boat {
  return {
    id: 1,
    make: 'Beneteau',
    model: 'Oceanis 40',
    isActive: true,
    createdDate: '2025-01-01',
    listingCount: 5,
    ...overrides,
  } as Boat;
}

/** Reset store to a clean state between tests. */
function resetStore() {
  boatStore.setBoats([]);
  boatStore.clearSelection();
  boatStore.clearError();
  boatStore.clearFilters();
  boatStore.clearComparison();
  boatStore.setFavoriteBoats([]);
  boatStore.clearBoatModelComparison();
  boatStore.clearBoatModelsFilters();
  boatStore.setFavoriteBoatModels([]);
}

// Tests

describe('boatStore', () => {
  beforeEach(() => {
    resetStore();
    vi.clearAllMocks();
  });

  // Initial state
  describe('initial state', () => {
    it('has empty boatListings array', () => {
      expect(boatStore.boatListings).toEqual([]);
    });

    it('has null selectedBoat', () => {
      expect(boatStore.selectedBoat).toBeNull();
    });

    it('has null searchResult', () => {
      expect(boatStore.searchResult).toBeNull();
    });

    it('has empty favoriteBoats array', () => {
      expect(boatStore.favoriteBoats).toEqual([]);
    });

    it('has empty comparisonBoats array', () => {
      expect(boatStore.comparisonBoats).toEqual([]);
    });

    it('has default filters with page 1, pageSize 20, sortBy updated desc', () => {
      expect(boatStore.filters).toEqual({
        page: 1,
        pageSize: 20,
        sortBy: 'updated',
        sortDirection: 'desc',
      });
    });

    it('has loading set to false', () => {
      expect(boatStore.loading).toBe(false);
    });

    it('has error set to null', () => {
      expect(boatStore.error).toBeNull();
    });

    it('has totalCount of 0 when no search result', () => {
      expect(boatStore.totalCount).toBe(0);
    });

    it('has empty boatDesigns array', () => {
      expect(boatStore.boatDesigns).toEqual([]);
    });

    it('has null selectedBoatModel', () => {
      expect(boatStore.selectedBoatModel).toBeNull();
    });

    it('has default boatModelsFilters', () => {
      expect(boatStore.boatModelsFilters).toEqual({ page: 1, pageSize: 20 });
    });
  });

  // searchBoatListings
  describe('searchBoatListings()', () => {
    it('updates boats and searchResult on successful response', async () => {
      const boats = [makeBoatListing({ id: 1 }), makeBoatListing({ id: 2 })];
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: boats, totalCount: 2, totalPages: 1, page: 1, pageSize: 20,
      } as any);

      const result = await boatStore.searchBoatListings();

      expect(result.boats).toHaveLength(2);
      expect(result.totalCount).toBe(2);
      expect(boatStore.boatListings).toHaveLength(2);
      expect(boatStore.totalCount).toBe(2);
      expect(boatStore.loading).toBe(false);
    });

    it('reads items from the PagedResult returned by getPaged', async () => {
      const boats = [makeBoatListing({ id: 5 })];
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: boats, totalCount: 1, totalPages: 1, page: 1, pageSize: 20,
      } as any);

      const result = await boatStore.searchBoatListings();

      expect(result.boats).toHaveLength(1);
      expect(result.totalCount).toBe(1);
    });

    it('merges incoming filters with existing store filters', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20,
      } as any);

      await boatStore.searchBoatListings({ makes: ['Catalina'], page: 2 });

      expect(apiService.getPaged).toHaveBeenCalledWith(
        '/api/listings',
        expect.objectContaining({
          makes: ['Catalina'],
          page: 2,
          pageSize: 20,
          sortBy: 'updated',
          sortDirection: 'desc',
        }),
        expect.objectContaining({ signal: expect.any(AbortSignal) }),
      );
    });

    it('sets loading to true during fetch', async () => {
      let capturedLoading: boolean | undefined;
      vi.mocked(apiService.getPaged).mockImplementation(async () => {
        capturedLoading = boatStore.loading;
        return { items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20 } as any;
      });

      await boatStore.searchBoatListings();
      expect(capturedLoading).toBe(true);
      expect(boatStore.loading).toBe(false);
    });

    it('resets loading on API failure', async () => {
      vi.mocked(apiService.getPaged).mockRejectedValue(new Error('Server error'));

      await expect(boatStore.searchBoatListings()).rejects.toThrow('Server error');
      expect(boatStore.loading).toBe(false);
    });

    it('sets error state on API failure', async () => {
      vi.mocked(apiService.getPaged).mockRejectedValue(new Error('Network timeout'));

      await expect(boatStore.searchBoatListings()).rejects.toThrow('Network timeout');
      expect(boatStore.error).toBe('Network timeout');
    });

    it('sends error notification on failure', async () => {
      vi.mocked(apiService.getPaged).mockRejectedValue(new Error('Bad request'));

      await expect(boatStore.searchBoatListings()).rejects.toThrow();
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Search failed' }),
      );
    });

    it('updates lastFetch on success', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20,
      } as any);

      const before = Date.now();
      await boatStore.searchBoatListings();
      expect(boatStore.lastFetch).toBeInstanceOf(Date);
      expect(boatStore.lastFetch!.getTime()).toBeGreaterThanOrEqual(before);
    });

    it('updates filters in store after search', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20,
      } as any);

      await boatStore.searchBoatListings({ makes: ['Hunter'], page: 3 });
      expect(boatStore.filters.makes).toEqual(['Hunter']);
      expect(boatStore.filters.page).toBe(3);
    });

    it('defaults totalPages to 1 and page to 1 when missing', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 0,
      } as any);

      const result = await boatStore.searchBoatListings();
      expect(result.totalPages).toBe(1);
      expect(result.currentPage).toBe(1);
    });
  });

  // T-0446: searchBoatListings generation guard + abort
  describe('searchBoatListings() race / abort guards', () => {
    it('discards a stale out-of-order response so newer state is not clobbered', async () => {
      // Two overlapping searchBoatListings() calls, each driving its own
      // separately-resolvable getPaged promise. We resolve the SECOND
      // (newer) call first, then the FIRST (stale) call. Without the
      // generation guard the first call's late response would overwrite the
      // state that the second call already committed.
      let resolveFirst!: (v: any) => void;
      let resolveSecond!: (v: any) => void;
      const firstPromise = new Promise((r) => { resolveFirst = r; });
      const secondPromise = new Promise((r) => { resolveSecond = r; });
      vi.mocked(apiService.getPaged)
        .mockReturnValueOnce(firstPromise as any)
        .mockReturnValueOnce(secondPromise as any);

      const firstBoats = [makeBoatListing({ id: 11, make: 'First', model: 'Old' })];
      const secondBoats = [
        makeBoatListing({ id: 21, make: 'Second', model: 'Newer' }),
        makeBoatListing({ id: 22, make: 'Second', model: 'Newer' }),
      ];

      const p1 = boatStore.searchBoatListings({ makes: ['StaleQuery'] });
      const p2 = boatStore.searchBoatListings({ makes: ['FreshQuery'] });

      // Newer call commits first...
      resolveSecond({ items: secondBoats, totalCount: 2, totalPages: 1, page: 1, pageSize: 20 });
      await p2;
      // ...then the stale call's response arrives late.
      resolveFirst({ items: firstBoats, totalCount: 1, totalPages: 1, page: 1, pageSize: 20 });
      await p1;

      // State must reflect the SECOND (newer) call, not the first's late data.
      expect(boatStore.boatListings).toHaveLength(2);
      expect(boatStore.boatListings.map((b) => b.id)).toEqual([21, 22]);
      expect(boatStore.totalCount).toBe(2);
      expect(boatStore.searchResult?.totalCount).toBe(2);
      expect(boatStore.searchResult?.boats.map((b) => b.id)).toEqual([21, 22]);
    });

    it('abortBoatListingsSearch aborts the in-flight request signal', async () => {
      let capturedSignal: AbortSignal | undefined;
      // Stay pending until the caller aborts, then reject like a real
      // interrupted fetch would. Rejecting lets searchBoatListings' catch +
      // finally run, restoring `loading` so the state does not leak into the
      // next test in this file.
      vi.mocked(apiService.getPaged).mockImplementation(
        async (_path: any, _filters: any, opts: any) => {
          capturedSignal = opts?.signal;
          await new Promise((_resolve, reject) => {
            opts?.signal?.addEventListener('abort', () =>
              reject(Object.assign(new DOMException('Aborted', 'AbortError'))),
            );
          });
          return { items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20 };
        },
      );

      const searchPromise = boatStore.searchBoatListings();

      // The mock captures the signal synchronously as the search starts.
      expect(capturedSignal).toBeInstanceOf(AbortSignal);
      expect(capturedSignal!.aborted).toBe(false);

      boatStore.abortBoatListingsSearch();

      expect(capturedSignal!.aborted).toBe(true);

      // The interrupted request rejects with an AbortError; the store
      // rethrows it (an expected outcome), and restores loading.
      await expect(searchPromise).rejects.toThrow('Aborted');
      expect(boatStore.loading).toBe(false);
    });
  });

  // searchBoatModels
  describe('searchBoatModels()', () => {
    it('updates boatDesigns on successful search', async () => {
      const boats = [makeBoat({ id: 1 }), makeBoat({ id: 2 })];
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: boats, totalCount: 2, totalPages: 1, page: 1 } as any,
      });

      const result = await boatStore.searchBoatModels();

      expect(result.boats).toHaveLength(2);
      expect(boatStore.boatDesigns).toHaveLength(2);
      expect(boatStore.boatModelsTotalCount).toBe(2);
    });

    it('merges with existing boatModelsFilters', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: [], totalCount: 0, totalPages: 1, page: 1 } as any,
      });

      await boatStore.searchBoatModels({ query: 'sloop' });

      expect(apiService.searchBoats).toHaveBeenCalledWith(
        expect.objectContaining({ query: 'sloop', page: 1, pageSize: 20 }),
      );
    });

    it('sets error state on failure', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: false,
        error: 'Models not found',
      });

      await expect(boatStore.searchBoatModels()).rejects.toThrow('Models not found');
      expect(boatStore.error).toBe('Models not found');
    });

    it('throws on invalid items format', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: 'bad', totalCount: 0 } as any,
      });

      await expect(boatStore.searchBoatModels()).rejects.toThrow('Invalid search response format');
    });

    it('resets loading after successful search', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: [], totalCount: 0, totalPages: 1, page: 1 } as any,
      });

      await boatStore.searchBoatModels();
      expect(boatStore.loading).toBe(false);
    });
  });

  // loadBoatListing (getBoatById)
  describe('loadBoatListing()', () => {
    it('fetches and sets selectedBoat', async () => {
      const boat = makeBoatListing({ id: 42, make: 'Hallberg-Rassy' });
      vi.mocked(apiService.getBoatListing).mockResolvedValue({
        success: true,
        data: boat,
      });

      const result = await boatStore.loadBoatListing(42);

      expect(result).toEqual(boat);
      expect(boatStore.selectedBoat).toEqual(boat);
      expect(apiService.getBoatListing).toHaveBeenCalledWith(42);
    });

    it('sets loading during fetch', async () => {
      let capturedLoading: boolean | undefined;
      vi.mocked(apiService.getBoatListing).mockImplementation(async () => {
        capturedLoading = boatStore.loading;
        return { success: true, data: makeBoatListing() };
      });

      await boatStore.loadBoatListing(1);
      expect(capturedLoading).toBe(true);
      expect(boatStore.loading).toBe(false);
    });

    it('sets error and sends notification on failure', async () => {
      vi.mocked(apiService.getBoatListing).mockResolvedValue({
        success: false,
        error: 'Not found',
      });

      await expect(boatStore.loadBoatListing(999)).rejects.toThrow('Not found');
      expect(boatStore.error).toBe('Not found');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Load Error' }),
      );
    });

    it('handles thrown exceptions', async () => {
      vi.mocked(apiService.getBoatListing).mockRejectedValue(new Error('Network error'));

      await expect(boatStore.loadBoatListing(1)).rejects.toThrow('Network error');
      expect(boatStore.loading).toBe(false);
      expect(boatStore.error).toBe('Network error');
    });
  });

  // loadBoat (boat model by ID)
  describe('loadBoat()', () => {
    it('fetches and sets selectedBoatModel', async () => {
      const boat = makeBoat({ id: 7, make: 'J/Boats', model: 'J/24' });
      vi.mocked(apiService.getBoat).mockResolvedValue({
        success: true,
        data: boat,
      });

      const result = await boatStore.loadBoat(7);
      expect(result).toEqual(boat);
      expect(boatStore.selectedBoatModel).toEqual(boat);
    });

    it('sets error on failure', async () => {
      vi.mocked(apiService.getBoat).mockResolvedValue({
        success: false,
        error: 'Boat design not found',
      });

      await expect(boatStore.loadBoat(999)).rejects.toThrow('Boat design not found');
      expect(boatStore.error).toBe('Boat design not found');
    });
  });

  // Favorites (boat listings)
  describe('favorites (boat listings)', () => {
    describe('loadFavorites()', () => {
      it('loads favorite IDs from API', async () => {
        vi.mocked(apiService.getFavorites).mockResolvedValue({
          success: true,
          data: { items: [{ boatId: 1 }, { boatId: 2 }] } as any,
        });

        await boatStore.loadFavorites();
        expect(boatStore.favoriteBoats).toEqual(['1', '2']);
      });

      it('returns empty array and sets empty favorites on failure', async () => {
        vi.mocked(apiService.getFavorites).mockResolvedValue({
          success: false,
          error: 'Auth required',
        });

        const result = await boatStore.loadFavorites();
        expect(result).toEqual([]);
        expect(boatStore.favoriteBoats).toEqual([]);
      });

      it('handles non-array items gracefully', async () => {
        vi.mocked(apiService.getFavorites).mockResolvedValue({
          success: true,
          data: { items: 'invalid' } as any,
        });

        const result = await boatStore.loadFavorites();
        expect(result).toEqual([]);
      });
    });

    describe('toggleFavorite()', () => {
      it('adds boat to favorites when not already favorited', async () => {
        vi.mocked(apiService.addToFavorites).mockResolvedValue({ success: true } as any);

        await boatStore.toggleFavorite(5);

        expect(apiService.addToFavorites).toHaveBeenCalledWith(5);
        expect(boatStore.favoriteBoats).toContain('5');
        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({ type: 'success', title: 'Added to Favorites' }),
        );
      });

      it('removes boat from favorites when already favorited', async () => {
        boatStore.setFavoriteBoats(['3']);
        vi.mocked(apiService.removeFromFavorites).mockResolvedValue({ success: true } as any);

        await boatStore.toggleFavorite(3);

        expect(apiService.removeFromFavorites).toHaveBeenCalledWith(3);
        expect(boatStore.favoriteBoats).not.toContain('3');
        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({ type: 'success', title: 'Removed from Favorites' }),
        );
      });

      it('accepts string boat IDs', async () => {
        vi.mocked(apiService.addToFavorites).mockResolvedValue({ success: true } as any);

        await boatStore.toggleFavorite('7');

        expect(apiService.addToFavorites).toHaveBeenCalledWith(7);
        expect(boatStore.favoriteBoats).toContain('7');
      });

      it('does not update UI if API call fails', async () => {
        vi.mocked(apiService.addToFavorites).mockResolvedValue({
          success: false,
          error: 'Failed to update favorites',
        } as any);

        await boatStore.toggleFavorite(99);

        expect(boatStore.favoriteBoats).not.toContain('99');
        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({ type: 'error', title: 'Favorite Error' }),
        );
      });

      it('shows specific message for "already in favorites" error', async () => {
        vi.mocked(apiService.addToFavorites).mockResolvedValue({
          success: false,
          error: 'Boat is already in favorites',
        } as any);

        await boatStore.toggleFavorite(1);

        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({
            message: 'This boat is already in your favorites',
          }),
        );
      });
    });

    describe('setFavoriteBoats()', () => {
      it('sets favorite boat IDs directly', () => {
        boatStore.setFavoriteBoats(['1', '2', '3']);
        expect(boatStore.favoriteBoats).toEqual(['1', '2', '3']);
      });
    });
  });

  // Comparison (boat listings)
  describe('comparison (boat listings)', () => {
    it('adds boat to comparison list', () => {
      const boat = makeBoatListing({ id: 1 });
      boatStore.addToComparison(boat);

      expect(boatStore.comparisonBoats).toHaveLength(1);
      expect(boatStore.comparisonBoats[0].id).toBe(1);
    });

    it('does not add duplicate boats', () => {
      const boat = makeBoatListing({ id: 1 });
      boatStore.addToComparison(boat);
      boatStore.addToComparison(boat);

      expect(boatStore.comparisonBoats).toHaveLength(1);
    });

    it('limits comparison to 3 boats by replacing oldest', () => {
      boatStore.addToComparison(makeBoatListing({ id: 1 }));
      boatStore.addToComparison(makeBoatListing({ id: 2 }));
      boatStore.addToComparison(makeBoatListing({ id: 3 }));
      boatStore.addToComparison(makeBoatListing({ id: 4 }));

      expect(boatStore.comparisonBoats).toHaveLength(3);
      // Newest is first, oldest (id=3) is replaced by id=4
      expect(boatStore.comparisonBoats.map(b => b.id)).toContain(4);
    });

    it('does not fire UI toast from the store — toasts are the caller’s responsibility', () => {
      // T-0443: prior behavior was that the store directly emitted a generic
      // "Added to Comparison" toast, which produced duplicate/overlapping
      // toasts when callers also surfaced their own contextual feedback
      // (e.g. the boat detail page's "View comparison" action toast).
      // The store now mutates state only; callers own the UX.
      boatStore.addToComparison(makeBoatListing({ id: 1, year: 2020, make: 'Beneteau', model: 'Oceanis 40' }));

      expect(notifications.add).not.toHaveBeenCalled();
    });

    it('removes boat by numeric id', () => {
      boatStore.addToComparison(makeBoatListing({ id: 1 }));
      boatStore.addToComparison(makeBoatListing({ id: 2 }));
      boatStore.removeFromComparison(1);

      expect(boatStore.comparisonBoats).toHaveLength(1);
      expect(boatStore.comparisonBoats[0].id).toBe(2);
    });

    it('removes boat by string id', () => {
      boatStore.addToComparison(makeBoatListing({ id: 5 }));
      boatStore.removeFromComparison('5');

      expect(boatStore.comparisonBoats).toHaveLength(0);
    });

    it('clears all comparison boats', () => {
      boatStore.addToComparison(makeBoatListing({ id: 1 }));
      boatStore.addToComparison(makeBoatListing({ id: 2 }));
      boatStore.clearComparison();

      expect(boatStore.comparisonBoats).toEqual([]);
    });
  });

  // Boat model comparison
  describe('comparison (boat models)', () => {
    it('adds boat model to comparison', () => {
      const boat = makeBoat({ id: 10 });
      boatStore.addToBoatModelComparison(boat);

      expect(boatStore.comparisonBoatModels).toHaveLength(1);
    });

    it('does not add duplicate boat models', () => {
      const boat = makeBoat({ id: 10 });
      boatStore.addToBoatModelComparison(boat);
      boatStore.addToBoatModelComparison(boat);

      expect(boatStore.comparisonBoatModels).toHaveLength(1);
    });

    it('limits to 3 and replaces oldest', () => {
      boatStore.addToBoatModelComparison(makeBoat({ id: 1 }));
      boatStore.addToBoatModelComparison(makeBoat({ id: 2 }));
      boatStore.addToBoatModelComparison(makeBoat({ id: 3 }));
      boatStore.addToBoatModelComparison(makeBoat({ id: 4 }));

      expect(boatStore.comparisonBoatModels).toHaveLength(3);
      expect(boatStore.comparisonBoatModels.map(b => b.id)).toContain(4);
    });

    it('removes by id', () => {
      boatStore.addToBoatModelComparison(makeBoat({ id: 1 }));
      boatStore.removeFromBoatModelComparison(1);

      expect(boatStore.comparisonBoatModels).toHaveLength(0);
    });

    it('clears all', () => {
      boatStore.addToBoatModelComparison(makeBoat({ id: 1 }));
      boatStore.clearBoatModelComparison();

      expect(boatStore.comparisonBoatModels).toEqual([]);
    });
  });

  // Filters
  describe('filters', () => {
    it('updateFilters merges new values into listing filters', () => {
      boatStore.updateFilters({ makes: ['Jeanneau'], page: 2 });

      expect(boatStore.filters.makes).toEqual(['Jeanneau']);
      expect(boatStore.filters.page).toBe(2);
      expect(boatStore.filters.pageSize).toBe(20);
    });

    it('clearFilters resets listing filters to defaults', () => {
      boatStore.updateFilters({ makes: ['Catalina'], page: 5 });
      boatStore.clearFilters();

      expect(boatStore.filters).toEqual({
        page: 1,
        pageSize: 20,
        sortBy: 'updated',
        sortDirection: 'desc',
      });
    });

    it('updateListingFilters updates listing filters', () => {
      boatStore.updateListingFilters({ minPrice: 10000 });
      expect(boatStore.filters.minPrice).toBe(10000);
    });

    it('updateBoatModelsFilters merges into model filters', () => {
      boatStore.updateBoatModelsFilters({ query: 'ketch' });
      expect(boatStore.boatModelsFilters.query).toBe('ketch');
      expect(boatStore.boatModelsFilters.page).toBe(1);
    });

    it('clearBoatModelsFilters resets model filters', () => {
      boatStore.updateBoatModelsFilters({ query: 'cutter', page: 3 });
      boatStore.clearBoatModelsFilters();
      expect(boatStore.boatModelsFilters).toEqual({ page: 1, pageSize: 20 });
    });

    it('updateBoatFilters also updates boatModelsFilters', () => {
      boatStore.updateBoatFilters({ designer: 'Sparkman & Stephens' });
      expect(boatStore.boatModelsFilters.designer).toBe('Sparkman & Stephens');
    });

    it('clearBoatFilters resets boatModelsFilters', () => {
      boatStore.updateBoatFilters({ designer: 'test' });
      boatStore.clearBoatFilters();
      expect(boatStore.boatModelsFilters).toEqual({ page: 1, pageSize: 20 });
    });
  });

  // Pagination
  describe('pagination', () => {
    it('setPagination does not crash when no searchResult exists yet', () => {
      // This test must run before any successful searchBoatListings in this block.
      // The store singleton may have searchResult from prior describe blocks,
      // so we verify it does not throw rather than checking for null.
      expect(() => {
        boatStore.setPagination({ total: 999, page: 7, pageSize: 20, totalPages: 50 });
      }).not.toThrow();
    });

    it('setPagination updates searchResult pagination fields', async () => {
      // First create a searchResult
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [makeBoatListing()], totalCount: 100, totalPages: 5, page: 1, pageSize: 20,
      } as any);
      await boatStore.searchBoatListings();

      boatStore.setPagination({ total: 200, page: 3, pageSize: 20, totalPages: 10 });

      expect(boatStore.searchResult?.totalCount).toBe(200);
      expect(boatStore.searchResult?.currentPage).toBe(3);
      expect(boatStore.searchResult?.totalPages).toBe(10);
    });

    it('page can be changed via updateFilters and re-search', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 100, totalPages: 5, page: 2, pageSize: 20,
      } as any);

      boatStore.updateFilters({ page: 2 });
      await boatStore.searchBoatListings();

      expect(boatStore.searchResult?.currentPage).toBe(2);
    });
  });

  // Selection
  describe('selection', () => {
    it('selectBoat sets the selectedBoat', () => {
      const boat = makeBoatListing({ id: 42 });
      boatStore.selectBoat(boat);
      expect(boatStore.selectedBoat).toEqual(boat);
    });

    it('setSelectedBoat sets the selectedBoat', () => {
      const boat = makeBoatListing({ id: 99 });
      boatStore.setSelectedBoat(boat);
      expect(boatStore.selectedBoat).toEqual(boat);
    });

    it('clearSelection nullifies selectedBoat', () => {
      boatStore.selectBoat(makeBoatListing());
      boatStore.clearSelection();
      expect(boatStore.selectedBoat).toBeNull();
    });
  });

  // Error handling
  describe('error handling', () => {
    it('clearError resets error to null', async () => {
      vi.mocked(apiService.getPaged).mockRejectedValue(new Error('Some error'));
      await boatStore.searchBoatListings().catch(() => {});
      expect(boatStore.error).toBe('Some error');

      boatStore.clearError();
      expect(boatStore.error).toBeNull();
    });

    it('error is cleared before new search', async () => {
      // First set an error
      vi.mocked(apiService.getPaged).mockRejectedValueOnce(new Error('First error'));
      await boatStore.searchBoatListings().catch(() => {});
      expect(boatStore.error).toBe('First error');

      // Next search should clear error at start
      let errorDuringSearch: string | null = 'not-checked';
      vi.mocked(apiService.getPaged).mockImplementation(async () => {
        errorDuringSearch = boatStore.error;
        return { items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20 } as any;
      });

      await boatStore.searchBoatListings();
      expect(errorDuringSearch).toBeNull();
    });

    it('handles non-Error thrown objects gracefully', async () => {
      vi.mocked(apiService.getPaged).mockRejectedValue('string error');

      await expect(boatStore.searchBoatListings()).rejects.toBe('string error');
      expect(boatStore.error).toBe('Search failed');
    });
  });

  // setBoats / addBoat / removeBoat / updateBoatPrice
  describe('real-time boat operations', () => {
    it('setBoats replaces the boats array', () => {
      const boats = [makeBoatListing({ id: 1 }), makeBoatListing({ id: 2 })];
      boatStore.setBoats(boats);
      expect(boatStore.boatListings).toHaveLength(2);
    });

    it('setBoats handles null gracefully', () => {
      boatStore.setBoats(null as any);
      expect(boatStore.boatListings).toEqual([]);
    });

    it('addBoat adds a new boat to the beginning', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [makeBoatListing({ id: 1 })], totalCount: 1, totalPages: 1, page: 1, pageSize: 20,
      } as any);
      await boatStore.searchBoatListings();

      boatStore.addBoat(makeBoatListing({ id: 2, make: 'New Boat' }));

      expect(boatStore.boatListings).toHaveLength(2);
      // New boat is first, verify totalCount also updated
      expect(boatStore.searchResult?.totalCount).toBe(2);
    });

    it('addBoat updates existing boat if same id', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [makeBoatListing({ id: 1, price: 50000 })], totalCount: 1, totalPages: 1, page: 1, pageSize: 20,
      } as any);
      await boatStore.searchBoatListings();

      boatStore.addBoat(makeBoatListing({ id: 1, price: 45000 }));

      // Should not increase count
      expect(boatStore.searchResult?.totalCount).toBe(1);
    });

    it('removeBoat removes boat from list', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [makeBoatListing({ id: 1 }), makeBoatListing({ id: 2 })], totalCount: 2, totalPages: 1, page: 1, pageSize: 20,
      } as any);
      await boatStore.searchBoatListings();

      boatStore.removeBoat(1);

      expect(boatStore.boatListings).toHaveLength(1);
      expect(boatStore.searchResult?.totalCount).toBe(1);
    });

    it('removeBoat clears selectedBoat if removed boat was selected', () => {
      const boat = makeBoatListing({ id: 5 });
      boatStore.setBoats([boat]);
      boatStore.selectBoat(boat);

      boatStore.removeBoat(5);
      expect(boatStore.selectedBoat).toBeNull();
    });

    it('removeBoat removes from favorites too', () => {
      boatStore.setFavoriteBoats(['5', '10']);
      boatStore.setBoats([makeBoatListing({ id: 5 })]);

      boatStore.removeBoat(5);
      expect(boatStore.favoriteBoats).not.toContain('5');
      expect(boatStore.favoriteBoats).toContain('10');
    });

    it('updateBoatPrice updates price in boats, searchResult, and selectedBoat', async () => {
      const boat = makeBoatListing({ id: 1, price: 50000 });
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [boat], totalCount: 1, totalPages: 1, page: 1, pageSize: 20,
      } as any);
      await boatStore.searchBoatListings();
      boatStore.selectBoat(boat);

      boatStore.updateBoatPrice(1, 42000);

      expect(boatStore.selectedBoat?.price).toBe(42000);
    });
  });

  // boatListings getter returns boats without pro-feature mutation
  describe('boatListings getter', () => {
    it('returns boats without adding isProFeature for non-pro users', () => {
      (authStore as any).user = null;
      boatStore.setBoats([makeBoatListing({ id: 1 })]);

      expect(boatStore.boatListings[0].isProFeature).toBeUndefined();
    });

    it('returns boats unchanged for Pro users', () => {
      (authStore as any).user = { roles: ['Pro'] };
      boatStore.setBoats([makeBoatListing({ id: 1 })]);

      expect(boatStore.boatListings[0].isProFeature).toBeUndefined();
    });

    it('preserves isProFeature when set by the backend', () => {
      (authStore as any).user = null;
      boatStore.setBoats([makeBoatListing({ id: 1, isProFeature: true } as any)]);

      expect(boatStore.boatListings[0].isProFeature).toBe(true);
    });
  });

  // Boat model favorites
  describe('favorites (boat models)', () => {
    describe('loadFavoriteBoatModels()', () => {
      it('loads favorite model IDs from API', async () => {
        vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({
          success: true,
          data: { items: [{ boatId: 100 }, { boatId: 200 }] } as any,
        });

        await boatStore.loadFavoriteBoatModels();
        expect(boatStore.favoriteBoatModels).toEqual(['100', '200']);
      });

      it('returns empty array on failure', async () => {
        vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({
          success: false,
          error: 'Auth required',
        });

        const result = await boatStore.loadFavoriteBoatModels();
        expect(result).toEqual([]);
        expect(boatStore.favoriteBoatModels).toEqual([]);
      });
    });

    describe('toggleBoatModelFavorite()', () => {
      it('adds model to favorites', async () => {
        vi.mocked(apiService.addBoatModelToFavorites).mockResolvedValue({ success: true } as any);

        await boatStore.toggleBoatModelFavorite(50);

        expect(apiService.addBoatModelToFavorites).toHaveBeenCalledWith(50);
        expect(boatStore.favoriteBoatModels).toContain('50');
      });

      it('removes model from favorites', async () => {
        boatStore.setFavoriteBoatModels(['50']);
        vi.mocked(apiService.removeBoatModelFromFavorites).mockResolvedValue({ success: true } as any);

        await boatStore.toggleBoatModelFavorite(50);

        expect(apiService.removeBoatModelFromFavorites).toHaveBeenCalledWith(50);
        expect(boatStore.favoriteBoatModels).not.toContain('50');
      });
    });

    describe('setFavoriteBoatModels()', () => {
      it('sets model favorites directly', () => {
        boatStore.setFavoriteBoatModels(['10', '20']);
        expect(boatStore.favoriteBoatModels).toEqual(['10', '20']);
      });
    });
  });

  // loadInitialData / loadInitialSpecsData
  describe('initial data loading', () => {
    // T-0446: `loadInitialData()` no longer fetches an unfiltered listings
    // page from the layout — that fetch raced per-route filtered fetches and
    // routinely won. It now only hydrates favorites; routes that want
    // listings call `searchBoatListings()` themselves.
    it('loadInitialData calls loadFavorites only (no listings fetch)', async () => {
      vi.mocked(apiService.getPaged).mockResolvedValue({
        items: [], totalCount: 0, totalPages: 1, page: 1, pageSize: 20,
      } as any);
      vi.mocked(apiService.getFavorites).mockResolvedValue({
        success: true,
        data: { items: [] } as any,
      });

      await boatStore.loadInitialData();

      expect(apiService.getPaged).not.toHaveBeenCalled();
      expect(apiService.getFavorites).toHaveBeenCalled();
    });

    it('loadInitialData handles errors without throwing', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue({
        success: false,
        error: 'Down',
      });

      // Should not throw
      await expect(boatStore.loadInitialData()).resolves.toBeUndefined();
    });

    it('loadInitialSpecsData calls searchBoatModels', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: [], totalCount: 0, totalPages: 1, page: 1 } as any,
      });

      await boatStore.loadInitialSpecsData();

      expect(apiService.searchBoats).toHaveBeenCalled();
    });

    it('loadInitialSpecsData handles errors without throwing', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: false,
        error: 'Down',
      });

      await expect(boatStore.loadInitialSpecsData()).resolves.toBeUndefined();
    });
  });
});
