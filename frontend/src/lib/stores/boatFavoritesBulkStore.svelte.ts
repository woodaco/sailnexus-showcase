/**
 * Boat-favorites bulk operations store. Owns:
 *  - The dashboard/favorites display payload load (`/api/favorites` +
 *    `/api/favorites/models`) with a shared 30s TTL guard so multiple
 *    panels mounting together collapse into one round-trip pair.
 *  - The bulk interest-status update workflow with per-item retry
 *    (3 attempts, 500ms backoff) and a residual failure list for the
 *    "X items failed" banner.
 *
 * Extracted from boatStore as part of Phase F2 store consolidation.
 * boatStore re-exports this surface as a facade so callers see one
 * canonical entry point (`boatStore.bulkUpdateStatus`,
 * `boatStore.loadFavoritePayloads`, etc.).
 */
import { apiService } from '../services/apiService';
import { updateFavoriteStatus } from '../services/favoriteStatusService';
import type {
  FavoriteBoatDto,
  FavoriteBoatModelDto,
} from '../types/boat';
import type { InterestStatusValue } from '../types/journey';
import { boatModelsStore } from './boatModelsStore.svelte';

export type BulkItemPhase = 'pending' | 'success' | 'failed';

export interface BulkStatusItem {
  boatId: number;
  phase: BulkItemPhase;
  attempts: number;
  error: string | null;
}

export interface BulkStatusRunResult {
  status: InterestStatusValue;
  total: number;
  succeeded: number;
  failed: BulkStatusItem[];
  succeededIds: number[];
}

const MAX_ATTEMPTS = 3;
const RETRY_BACKOFF_MS = 500;
const LOAD_TTL_MS = 30_000;

function sleep(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function extractItemsAndTotal<T>(payload: unknown): { items: T[]; total: number } {
  const paged = (payload ?? {}) as { items?: T[]; totalCount?: number };
  const items = Array.isArray(paged.items) ? paged.items : [];
  const totalRaw = paged.totalCount ?? 0;
  const total = totalRaw > 0 ? totalRaw : items.length;
  return { items, total };
}

interface State {
  // Display payloads
  listings: FavoriteBoatDto[];
  listingsTotal: number;
  models: FavoriteBoatModelDto[];
  modelsTotal: number;
  loading: boolean;
  lastLoadedAt: number | null;

  // Bulk status update
  bulkRunning: boolean;
  bulkStatus: InterestStatusValue | null;
  bulkItems: BulkStatusItem[];
  bulkFailed: BulkStatusItem[];
  bulkLastRunAt: string | null;
}

const initialState: State = {
  listings: [],
  listingsTotal: 0,
  models: [],
  modelsTotal: 0,
  loading: false,
  lastLoadedAt: null,
  bulkRunning: false,
  bulkStatus: null,
  bulkItems: [],
  bulkFailed: [],
  bulkLastRunAt: null,
};

function createBoatFavoritesBulkStore() {
  let state = $state<State>(initialState);
  let inflightLoad: Promise<void> | null = null;
  // Monotonic counter for `load()` invocations. A GET pair that resolves
  // after a more-recent `invalidate()` (e.g. fired from a toggleFavorite
  // write) must not push stale ids into the listing-id mirror.
  let loadGeneration = 0;

  /** Mirror listing IDs into a sibling store (used by boatStore to keep
   *  `favoriteBoats` accurate after a payload load). */
  let onListingIdsLoaded: ((ids: string[]) => void) | null = null;

  return {
    get listings() { return state.listings; },
    get listingsTotal() { return state.listingsTotal; },
    get models() { return state.models; },
    get modelsTotal() { return state.modelsTotal; },
    get loading() { return state.loading; },
    get lastLoadedAt() { return state.lastLoadedAt; },
    get bulkRunning() { return state.bulkRunning; },
    get bulkStatus() { return state.bulkStatus; },
    get bulkItems() { return state.bulkItems; },
    get bulkFailed() { return state.bulkFailed; },
    get bulkLastRunAt() { return state.bulkLastRunAt; },

    /** Wire the boatStore listing-id mirror callback (called once at boot). */
    setListingIdMirror(cb: (ids: string[]) => void) {
      onListingIdsLoaded = cb;
    },

    /**
     * Single canonical fetch for the user's favorited listings AND models.
     * Re-entrant: concurrent callers share the same in-flight promise;
     * subsequent calls within LOAD_TTL_MS short-circuit. Pass `force: true`
     * to bypass the TTL after a write.
     */
    async load(options?: { force?: boolean; pageSize?: number }): Promise<void> {
      const force = options?.force === true;
      const pageSize = options?.pageSize ?? 8;
      const now = Date.now();
      if (!force && state.lastLoadedAt !== null && now - state.lastLoadedAt < LOAD_TTL_MS) {
        return;
      }
      if (inflightLoad) return inflightLoad;

      const generation = ++loadGeneration;
      state.loading = true;
      inflightLoad = (async () => {
        try {
          const [listingsRes, modelsRes] = await Promise.all([
            apiService.getFavorites(1, pageSize),
            apiService.getFavoriteBoatModels(1, pageSize),
          ]);

          if (listingsRes.success && listingsRes.data) {
            const { items, total } = extractItemsAndTotal<FavoriteBoatDto>(listingsRes.data);
            state.listings = items;
            state.listingsTotal = total;
            const ids = items
              .map((f) => f.boatId ?? f.id)
              .filter((id): id is number => typeof id === 'number')
              .map((id) => id.toString());
            // Drop the mirror callback if a newer load() (or invalidate
            // bumping the generation indirectly via a fresh load) has
            // started — its result will overwrite ours anyway, and this
            // payload may already be stale relative to a write.
            if (generation === loadGeneration) {
              onListingIdsLoaded?.(ids);
            }
          } else {
            state.listings = [];
            state.listingsTotal = 0;
          }

          if (modelsRes.success && modelsRes.data) {
            const { items, total } = extractItemsAndTotal<FavoriteBoatModelDto>(modelsRes.data);
            state.models = items;
            state.modelsTotal = total;
            const modelIds = items
              .map((f) => {
                const id = f.boatId ?? f.id;
                return typeof id === 'number' ? id.toString() : null;
              })
              .filter((s): s is string => s !== null);
            boatModelsStore.setFavorites(modelIds);
          } else {
            state.models = [];
            state.modelsTotal = 0;
          }

          state.lastLoadedAt = Date.now();
        } finally {
          state.loading = false;
          inflightLoad = null;
        }
      })();
      return inflightLoad;
    },

    invalidate() {
      state.lastLoadedAt = null;
      // Bump the load generation so any in-flight load() that resolves
      // AFTER this invalidate (e.g. fired by a write that races a mount)
      // is dropped before its stale ids reach the listing-id mirror.
      loadGeneration++;
    },

    /**
     * Bulk-update interest status across many favorites with per-item
     * retry. Caller patches local rows via `succeededIds` and renders the
     * residual failure banner from the returned `failed` list.
     */
    async bulkUpdateStatus(
      boatIds: number[],
      status: InterestStatusValue,
    ): Promise<BulkStatusRunResult> {
      if (state.bulkRunning) {
        throw new Error('A bulk status update is already in progress.');
      }
      const unique = Array.from(new Set(boatIds));
      state.bulkRunning = true;
      state.bulkStatus = status;
      state.bulkItems = unique.map((id) => ({
        boatId: id, phase: 'pending', attempts: 0, error: null,
      }));
      state.bulkFailed = [];

      try {
        for (let round = 0; round < MAX_ATTEMPTS; round++) {
          const todo = state.bulkItems.filter((item) => item.phase !== 'success');
          if (todo.length === 0) break;
          if (round > 0) await sleep(RETRY_BACKOFF_MS);

          const settled = await Promise.allSettled(
            todo.map(async (item) => {
              item.attempts += 1;
              try {
                const ok = await updateFavoriteStatus(item.boatId, status);
                if (ok === null) throw new Error('Server rejected the status update.');
                return item;
              } catch (err) {
                const message = err instanceof Error ? err.message : 'Unknown error';
                throw Object.assign(new Error(message), { __item: item });
              }
            }),
          );

          for (const r of settled) {
            if (r.status === 'fulfilled') {
              r.value.phase = 'success';
              r.value.error = null;
            } else {
              const item = (r.reason as { __item?: BulkStatusItem }).__item;
              if (item) {
                item.phase = 'failed';
                item.error = r.reason instanceof Error ? r.reason.message : 'Unknown error';
              }
            }
          }
        }

        const succeededItems = state.bulkItems.filter((i) => i.phase === 'success');
        const failedItems = state.bulkItems.filter((i) => i.phase !== 'success');
        state.bulkFailed = failedItems.map((i) => ({ ...i }));
        state.bulkLastRunAt = new Date().toISOString();

        return {
          status,
          total: unique.length,
          succeeded: succeededItems.length,
          failed: state.bulkFailed,
          succeededIds: succeededItems.map((i) => i.boatId),
        };
      } finally {
        state.bulkRunning = false;
      }
    },

    async retryFailed(): Promise<BulkStatusRunResult> {
      if (state.bulkStatus === null) {
        throw new Error('No prior bulk status update to retry.');
      }
      if (state.bulkFailed.length === 0) {
        throw new Error('No failed items to retry.');
      }
      const ids = state.bulkFailed.map((i) => i.boatId);
      return this.bulkUpdateStatus(ids, state.bulkStatus);
    },

    clearFailed() {
      state.bulkFailed = [];
    },

    reset() {
      state = { ...initialState };
      inflightLoad = null;
    },
  };
}

export const boatFavoritesBulkStore = createBoatFavoritesBulkStore();
