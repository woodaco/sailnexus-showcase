vi.mock('$lib/services/apiService', () => ({
  apiService: {
    searchBoats: vi.fn(),
    getBoat: vi.fn(),
    getFavoriteBoatModels: vi.fn(),
    addBoatModelToFavorites: vi.fn(),
    removeBoatModelFromFavorites: vi.fn(),
  },
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
}));

function pagedBoats(items: unknown[], overrides: Record<string, unknown> = {}) {
  return {
    success: true as const,
    data: {
      items,
      totalCount: items.length,
      totalPages: 1,
      page: 1,
      ...overrides,
    },
  } as unknown as Awaited<ReturnType<typeof import('$lib/services/apiService')['apiService']['searchBoats']>>;
}

type Boat = import('$lib/types/boat').Boat;
function makeBoat(overrides: Partial<Boat> = {}): Boat {
  return {
    id: 1,
    make: 'Catalina',
    model: '320',
    year: 1998,
    ...overrides,
  } as Boat;
}

describe('boatModelsStore', () => {
  let store: typeof import('../boatModelsStore.svelte')['boatModelsStore'];
  let apiService: typeof import('$lib/services/apiService')['apiService'];
  let notifications: typeof import('$lib/stores/toastStore.svelte')['notifications'];

  beforeEach(async () => {
    const mod = await import('../boatModelsStore.svelte');
    const apiMod = await import('$lib/services/apiService');
    const notifMod = await import('$lib/stores/toastStore.svelte');
    store = mod.boatModelsStore;
    apiService = apiMod.apiService;
    notifications = notifMod.notifications;
    store.reset();
  });

  describe('initial state', () => {
    it('starts empty with sane defaults', () => {
      expect(store.boatModels).toEqual([]);
      expect(store.searchResult).toBeNull();
      expect(store.selectedBoatModel).toBeNull();
      expect(store.favoriteBoatModels).toEqual([]);
      expect(store.totalCount).toBe(0);
      expect(store.loading).toBe(false);
      expect(store.error).toBeNull();
      expect(store.lastFetch).toBeNull();
      expect(store.filters).toEqual({ page: 1, pageSize: 20 });
    });
  });

  describe('search', () => {
    it('merges new filters into stored filters and populates the result', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue(
        pagedBoats([makeBoat({ id: 1 }), makeBoat({ id: 2 })], { totalCount: 12, totalPages: 3, page: 2 }),
      );

      const result = await store.search({ page: 2 });

      expect(apiService.searchBoats).toHaveBeenCalledWith({ page: 2, pageSize: 20 });
      expect(result.boats).toHaveLength(2);
      expect(result.totalCount).toBe(12);
      expect(result.totalPages).toBe(3);
      expect(result.currentPage).toBe(2);
      expect(store.boatModels).toHaveLength(2);
      expect(store.totalCount).toBe(12);
      expect(store.lastFetch).toBeInstanceOf(Date);
      expect(store.loading).toBe(false);
      expect(store.error).toBeNull();
    });

    it('throws and surfaces an error toast when the API returns success: false', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({ success: false, error: 'Boom' });

      await expect(store.search()).rejects.toThrow('Boom');
      expect(store.error).toBe('Boom');
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error' }));
      expect(store.loading).toBe(false);
    });

    it('throws when items is not an array', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: 'oops', totalCount: 0, totalPages: 1, page: 1 } as unknown as Awaited<
          ReturnType<typeof apiService.searchBoats>
        >['data'],
      });

      await expect(store.search()).rejects.toThrow(/Invalid search response format/);
    });

    it('defaults pagination fields when the API omits them', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({
        success: true,
        data: { items: [makeBoat()] } as unknown as Parameters<typeof pagedBoats>[1],
      });

      const result = await store.search();

      expect(result.totalCount).toBe(0);
      expect(result.totalPages).toBe(1);
      expect(result.currentPage).toBe(1);
    });

    it('clears the error flag at the start of a new search', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValueOnce({ success: false, error: 'first fail' });
      await expect(store.search()).rejects.toThrow();
      expect(store.error).toBe('first fail');

      vi.mocked(apiService.searchBoats).mockResolvedValueOnce(pagedBoats([makeBoat()]));
      await store.search();
      expect(store.error).toBeNull();
    });
  });

  describe('load (single boat)', () => {
    it('stores the boat into selectedBoatModel on success', async () => {
      const boat = makeBoat({ id: 42 });
      vi.mocked(apiService.getBoat).mockResolvedValue({ success: true, data: boat });

      const result = await store.load(42);

      expect(apiService.getBoat).toHaveBeenCalledWith(42);
      expect(result).toBe(boat);
      expect(store.selectedBoatModel).toEqual(boat);
    });

    it('throws and toasts on failure', async () => {
      vi.mocked(apiService.getBoat).mockResolvedValue({ success: false, error: 'Not found' });
      await expect(store.load(99)).rejects.toThrow('Not found');
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error' }));
    });
  });

  describe('updateFilters / clearFilters', () => {
    it('updateFilters merges the partial into existing filters', () => {
      store.updateFilters({ page: 5 });
      expect(store.filters).toMatchObject({ page: 5, pageSize: 20 });
      store.updateFilters({ pageSize: 50 });
      expect(store.filters).toMatchObject({ page: 5, pageSize: 50 });
    });

    it('clearFilters resets to defaults', () => {
      store.updateFilters({ page: 5, pageSize: 100 });
      store.clearFilters();
      expect(store.filters).toEqual({ page: 1, pageSize: 20 });
    });
  });

  describe('loadFavorites', () => {
    it('extracts boatId/id from each favorite and stores as string IDs', async () => {
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({
        success: true,
        data: { items: [{ boatId: 10 }, { id: 20 }, { boatId: 30, id: 31 }] } as unknown as Awaited<
          ReturnType<typeof apiService.getFavoriteBoatModels>
        >['data'],
      });

      const result = await store.loadFavorites();

      expect(result).toHaveLength(3);
      // boatId wins over id when both present
      expect(store.favoriteBoatModels).toEqual(['10', '20', '30']);
      expect(store.favoritesLoading).toBe(false);
    });

    it('drops favorites with no usable id', async () => {
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({
        success: true,
        data: { items: [{ boatId: 1 }, {}, { id: null }] } as unknown as Awaited<
          ReturnType<typeof apiService.getFavoriteBoatModels>
        >['data'],
      });

      await store.loadFavorites();

      expect(store.favoriteBoatModels).toEqual(['1']);
    });

    it('returns [] and resets favorites on API failure (no throw)', async () => {
      // Pre-populate then fail
      store.setFavorites(['stale']);
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({ success: false });

      const result = await store.loadFavorites();

      expect(result).toEqual([]);
      expect(store.favoriteBoatModels).toEqual([]);
    });

    it('returns [] and resets favorites when items is missing', async () => {
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue({
        success: true,
        data: {} as unknown as Awaited<
          ReturnType<typeof apiService.getFavoriteBoatModels>
        >['data'],
      });

      const result = await store.loadFavorites();
      expect(result).toEqual([]);
    });
  });

  describe('setFavorites', () => {
    it('overwrites the favorites list directly', () => {
      store.setFavorites(['1', '2', '3']);
      expect(store.favoriteBoatModels).toEqual(['1', '2', '3']);
      store.setFavorites([]);
      expect(store.favoriteBoatModels).toEqual([]);
    });
  });

  describe('toggleFavorite', () => {
    it('adds the boat when not currently favorited', async () => {
      vi.mocked(apiService.addBoatModelToFavorites).mockResolvedValue({ success: true, data: undefined });

      await store.toggleFavorite(7);

      expect(apiService.addBoatModelToFavorites).toHaveBeenCalledWith(7);
      expect(store.favoriteBoatModels).toContain('7');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Added to Favorites' }),
      );
    });

    it('removes the boat when currently favorited', async () => {
      store.setFavorites(['7']);
      vi.mocked(apiService.removeBoatModelFromFavorites).mockResolvedValue({ success: true, data: undefined });

      await store.toggleFavorite('7');

      expect(apiService.removeBoatModelFromFavorites).toHaveBeenCalledWith(7);
      expect(store.favoriteBoatModels).not.toContain('7');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Removed from Favorites' }),
      );
    });

    it('shows a friendly "already in favorites" message when the API reports it', async () => {
      vi.mocked(apiService.addBoatModelToFavorites).mockResolvedValue({
        success: false,
        error: 'Boat is already in favorites',
      });

      await store.toggleFavorite(8);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', message: expect.stringMatching(/already in your favorites/) }),
      );
      // State unchanged on failure
      expect(store.favoriteBoatModels).not.toContain('8');
    });

    it('shows a generic error message for other failures (and does not mutate state)', async () => {
      vi.mocked(apiService.addBoatModelToFavorites).mockResolvedValue({
        success: false,
        error: 'Server unreachable',
      });

      await store.toggleFavorite(9);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', message: expect.stringMatching(/Please try again/) }),
      );
      expect(store.favoriteBoatModels).not.toContain('9');
    });
  });

  describe('clearError', () => {
    it('drops the error string', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue({ success: false, error: 'oh no' });
      await expect(store.search()).rejects.toThrow();
      expect(store.error).toBe('oh no');
      store.clearError();
      expect(store.error).toBeNull();
    });
  });

  describe('reset', () => {
    it('returns the store to initial state', async () => {
      vi.mocked(apiService.searchBoats).mockResolvedValue(pagedBoats([makeBoat()]));
      await store.search();
      store.setFavorites(['1']);
      store.updateFilters({ page: 5 });
      expect(store.boatModels).toHaveLength(1);

      store.reset();

      expect(store.boatModels).toEqual([]);
      expect(store.favoriteBoatModels).toEqual([]);
      expect(store.searchResult).toBeNull();
      expect(store.filters).toEqual({ page: 1, pageSize: 20 });
    });
  });
});
