import { InterestStatus } from '$lib/types/journey';
import type { UpdateFavoriteStatusResponse } from '$lib/services/favoriteStatusService';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getFavorites: vi.fn(),
    getFavoriteBoatModels: vi.fn(),
  },
}));

vi.mock('$lib/services/favoriteStatusService', () => ({
  updateFavoriteStatus: vi.fn(),
}));

const SUCCESS_RESPONSE: UpdateFavoriteStatusResponse = {
  success: true,
  status: 1,
  statusName: 'Pursuing',
  statusChangedAt: '2026-01-01T00:00:00Z',
};

vi.mock('$lib/stores/boatModelsStore.svelte', () => ({
  boatModelsStore: {
    setFavorites: vi.fn(),
  },
}));

// Test stubs intentionally omit all-but-the-IDs the store cares about
// (id + boatId). Cast to `never` to satisfy the tightened wire types
// without bloating every fixture with placeholder price/createdAt/etc.
function pagedFavorites(items: Array<{ id?: number; boatId?: number }>, totalCount?: number) {
  return {
    success: true as const,
    data: { items: items as never, totalCount: totalCount ?? items.length },
  };
}

describe('boatFavoritesBulkStore', () => {
  let store: typeof import('../boatFavoritesBulkStore.svelte')['boatFavoritesBulkStore'];
  let apiService: typeof import('$lib/services/apiService')['apiService'];
  let updateFavoriteStatus: typeof import('$lib/services/favoriteStatusService')['updateFavoriteStatus'];
  let boatModelsStore: typeof import('$lib/stores/boatModelsStore.svelte')['boatModelsStore'];

  beforeEach(async () => {
    const mod = await import('../boatFavoritesBulkStore.svelte');
    const apiMod = await import('$lib/services/apiService');
    const favSvcMod = await import('$lib/services/favoriteStatusService');
    const modelsMod = await import('$lib/stores/boatModelsStore.svelte');
    store = mod.boatFavoritesBulkStore;
    apiService = apiMod.apiService;
    updateFavoriteStatus = favSvcMod.updateFavoriteStatus;
    boatModelsStore = modelsMod.boatModelsStore;
    store.reset();
    // setListingIdMirror persists across reset; clear it explicitly here.
    store.setListingIdMirror(() => {});
  });

  describe('load', () => {
    it('hits both favorites endpoints and populates listings + models', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(
        pagedFavorites([{ id: 1, boatId: 1 }, { id: 2, boatId: 2 }], 2),
      );
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(
        pagedFavorites([{ id: 100, boatId: 100 }], 7),
      );

      await store.load();

      expect(apiService.getFavorites).toHaveBeenCalledWith(1, 8);
      expect(apiService.getFavoriteBoatModels).toHaveBeenCalledWith(1, 8);
      expect(store.listings).toHaveLength(2);
      expect(store.listingsTotal).toBe(2);
      expect(store.models).toHaveLength(1);
      // totalCount > items.length is honored over the fallback
      expect(store.modelsTotal).toBe(7);
      expect(store.lastLoadedAt).not.toBeNull();
      expect(store.loading).toBe(false);
    });

    it('mirrors listing ids into the boatStore listing-id callback', async () => {
      const mirror = vi.fn();
      store.setListingIdMirror(mirror);
      vi.mocked(apiService.getFavorites).mockResolvedValue(
        pagedFavorites([{ id: 11, boatId: 11 }, { id: 22, boatId: 22 }]),
      );
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load();

      expect(mirror).toHaveBeenCalledWith(['11', '22']);
    });

    it('mirrors model ids into boatModelsStore.setFavorites', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(
        pagedFavorites([{ id: 5, boatId: 5 }, { id: 6, boatId: 6 }]),
      );

      await store.load();

      expect(boatModelsStore.setFavorites).toHaveBeenCalledWith(['5', '6']);
    });

    it('falls back to items.length when the API omits a usable totalCount', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue({
        success: true,
        data: { items: [{ id: 1, boatId: 1 }, { id: 2, boatId: 2 }] as never, totalCount: 0 },
      });
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load();

      expect(store.listingsTotal).toBe(2);
    });

    it('clears prior data when a request returns success: false', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValueOnce(
        pagedFavorites([{ id: 1, boatId: 1 }]),
      );
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValueOnce(pagedFavorites([{ id: 9, boatId: 9 }]));
      await store.load();
      expect(store.listings).toHaveLength(1);

      // Force a second load that fails for both
      vi.mocked(apiService.getFavorites).mockResolvedValueOnce({ success: false });
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValueOnce({ success: false });
      await store.load({ force: true });

      expect(store.listings).toEqual([]);
      expect(store.listingsTotal).toBe(0);
      expect(store.models).toEqual([]);
      expect(store.modelsTotal).toBe(0);
    });

    it('respects the 30s TTL — second call within window short-circuits', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([{ id: 1, boatId: 1 }]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load();
      await store.load();

      expect(apiService.getFavorites).toHaveBeenCalledTimes(1);
      expect(apiService.getFavoriteBoatModels).toHaveBeenCalledTimes(1);
    });

    it('force: true bypasses the TTL', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([{ id: 1, boatId: 1 }]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load();
      await store.load({ force: true });

      expect(apiService.getFavorites).toHaveBeenCalledTimes(2);
    });

    it('deduplicates concurrent calls onto a single in-flight promise', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([{ id: 1, boatId: 1 }]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await Promise.all([store.load(), store.load(), store.load()]);

      expect(apiService.getFavorites).toHaveBeenCalledTimes(1);
    });

    it('honours a custom pageSize argument', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load({ pageSize: 25 });

      expect(apiService.getFavorites).toHaveBeenCalledWith(1, 25);
      expect(apiService.getFavoriteBoatModels).toHaveBeenCalledWith(1, 25);
    });

    it('drops listing-id mirror updates when a newer load() races ahead', async () => {
      const mirror = vi.fn();
      store.setListingIdMirror(mirror);

      // Slow first load
      type GetFavoritesReturn = Awaited<ReturnType<typeof apiService.getFavorites>>;
      let resolveSlow!: (v: GetFavoritesReturn) => void;
      vi.mocked(apiService.getFavorites).mockImplementationOnce(
        () => new Promise<GetFavoritesReturn>((r) => { resolveSlow = r; }),
      );
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValueOnce(pagedFavorites([]));

      const slow = store.load();

      // Invalidate while the slow load is in flight, then start a fast load.
      // The slow load's mirror callback must NOT fire — its generation is stale.
      store.invalidate();

      vi.mocked(apiService.getFavorites).mockResolvedValueOnce(
        pagedFavorites([{ id: 99, boatId: 99 }]),
      );
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValueOnce(pagedFavorites([]));

      // The slow load is still in inflightLoad — second load() will return that
      // same promise per dedupe semantics. To actually start a second fetch we
      // need the first to resolve first.
      resolveSlow(pagedFavorites([{ id: 1, boatId: 1 }]) as GetFavoritesReturn);
      await slow;

      // The slow load's generation was bumped by invalidate() before commit, so
      // its mirror callback is dropped.
      expect(mirror).not.toHaveBeenCalled();
    });
  });

  describe('invalidate', () => {
    it('clears lastLoadedAt so the next load re-fetches', async () => {
      vi.mocked(apiService.getFavorites).mockResolvedValue(pagedFavorites([]));
      vi.mocked(apiService.getFavoriteBoatModels).mockResolvedValue(pagedFavorites([]));

      await store.load();
      store.invalidate();
      await store.load();

      expect(apiService.getFavorites).toHaveBeenCalledTimes(2);
    });
  });

  describe('bulkUpdateStatus', () => {
    it('marks every item succeeded when the service resolves true', async () => {
      vi.mocked(updateFavoriteStatus).mockResolvedValue(SUCCESS_RESPONSE);

      const result = await store.bulkUpdateStatus([1, 2, 3], InterestStatus.Pursuing);

      expect(result.total).toBe(3);
      expect(result.succeeded).toBe(3);
      expect(result.failed).toEqual([]);
      expect(result.succeededIds).toEqual([1, 2, 3]);
      expect(result.status).toBe(InterestStatus.Pursuing);
      expect(updateFavoriteStatus).toHaveBeenCalledTimes(3);
      expect(store.bulkRunning).toBe(false);
      expect(store.bulkLastRunAt).not.toBeNull();
    });

    it('deduplicates duplicate ids in the input', async () => {
      vi.mocked(updateFavoriteStatus).mockResolvedValue(SUCCESS_RESPONSE);

      const result = await store.bulkUpdateStatus([1, 1, 2, 2, 2], InterestStatus.Pursuing);

      expect(result.total).toBe(2);
      expect(updateFavoriteStatus).toHaveBeenCalledTimes(2);
    });

    it('treats updateFavoriteStatus(null) as a failure (server rejection)', async () => {
      vi.mocked(updateFavoriteStatus).mockResolvedValue(null);

      const result = await store.bulkUpdateStatus([1], InterestStatus.Pursuing);

      expect(result.succeeded).toBe(0);
      expect(result.failed).toHaveLength(1);
      expect(result.failed[0].error).toMatch(/rejected/i);
      // 3 attempts (MAX_ATTEMPTS), one per round
      expect(updateFavoriteStatus).toHaveBeenCalledTimes(3);
    });

    it('retries failed items in subsequent rounds and recovers if they succeed', async () => {
      // First attempt for boat 2 throws; subsequent attempts succeed.
      let twoCalls = 0;
      vi.mocked(updateFavoriteStatus).mockImplementation(async (boatId) => {
        if (boatId === 2) {
          twoCalls += 1;
          if (twoCalls === 1) throw new Error('transient');
        }
        return SUCCESS_RESPONSE;
      });

      const result = await store.bulkUpdateStatus([1, 2, 3], InterestStatus.Pursuing);

      expect(result.succeeded).toBe(3);
      expect(result.failed).toEqual([]);
      // boat 1 + 3 each called once; boat 2 called twice → 4 total
      expect(updateFavoriteStatus).toHaveBeenCalledTimes(4);
    });

    it('refuses to start a second bulk update while one is running', async () => {
      let resolve!: (v: UpdateFavoriteStatusResponse | null) => void;
      vi.mocked(updateFavoriteStatus).mockImplementation(
        () => new Promise<UpdateFavoriteStatusResponse | null>((r) => { resolve = r; }),
      );

      const first = store.bulkUpdateStatus([1], InterestStatus.Pursuing);
      await expect(store.bulkUpdateStatus([2], InterestStatus.Pursuing)).rejects.toThrow(/already in progress/);
      resolve(SUCCESS_RESPONSE);
      await first;
    });

    it('toggles bulkRunning around the operation', async () => {
      let snapshotDuringRun = false;
      vi.mocked(updateFavoriteStatus).mockImplementation(async () => {
        snapshotDuringRun = store.bulkRunning;
        return SUCCESS_RESPONSE;
      });

      await store.bulkUpdateStatus([1], InterestStatus.Pursuing);

      expect(snapshotDuringRun).toBe(true);
      expect(store.bulkRunning).toBe(false);
    });
  });

  describe('retryFailed', () => {
    it('re-runs only the failed ids using the prior status', async () => {
      // First run: 1 succeeds, 2 fails permanently
      vi.mocked(updateFavoriteStatus).mockImplementation(async (boatId) => {
        if (boatId === 2) return null;
        return SUCCESS_RESPONSE;
      });

      await store.bulkUpdateStatus([1, 2], InterestStatus.Pursuing);
      expect(store.bulkFailed).toHaveLength(1);

      // Now stub so 2 succeeds on retry
      vi.mocked(updateFavoriteStatus).mockReset();
      vi.mocked(updateFavoriteStatus).mockResolvedValue(SUCCESS_RESPONSE);

      const result = await store.retryFailed();

      expect(result.total).toBe(1);
      expect(result.succeededIds).toEqual([2]);
      expect(updateFavoriteStatus).toHaveBeenCalledWith(2, InterestStatus.Pursuing);
    });

    it('throws when there is no prior bulk status to retry', async () => {
      await expect(store.retryFailed()).rejects.toThrow(/No prior bulk status update/);
    });

    it('throws when there are no failed items', async () => {
      vi.mocked(updateFavoriteStatus).mockResolvedValue(SUCCESS_RESPONSE);
      await store.bulkUpdateStatus([1], InterestStatus.Pursuing);
      await expect(store.retryFailed()).rejects.toThrow(/No failed items/);
    });
  });

  describe('clearFailed', () => {
    it('empties the failed-items banner', async () => {
      vi.mocked(updateFavoriteStatus).mockResolvedValue(null);
      await store.bulkUpdateStatus([1], InterestStatus.Pursuing);
      expect(store.bulkFailed.length).toBeGreaterThan(0);

      store.clearFailed();
      expect(store.bulkFailed).toEqual([]);
    });
  });
});
