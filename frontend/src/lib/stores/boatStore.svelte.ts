import { notifications } from './toastStore.svelte';
import { logger } from '../utils/logger';
import { apiService } from '../services/apiService';

const log = logger.scoped('BoatStore');
import { subscriptionStore } from './subscriptionStore.svelte';
import { boatModelsStore } from './boatModelsStore.svelte';
import { boatComparisonStore } from './boatComparisonStore.svelte';
import { boatFavoritesBulkStore, type BulkStatusRunResult } from './boatFavoritesBulkStore.svelte';
import type {
  Boat,
  BoatListing,
  BoatListingSearchRequest,
  BoatSearchRequest,
  BoatListingSearchResult,
  FavoriteBoatDto
} from '../types/boat';
import { toInterestStatus, type InterestStatusValue } from '../types/journey';

export type { BulkStatusItem, BulkStatusRunResult, BulkItemPhase } from './boatFavoritesBulkStore.svelte';

// Monotonic counter for `searchBoatListings` invocations. Module-scoped so
// concurrent calls (e.g. layout's bootstrap fetch racing the boat-listings
// page's filtered fetch — see T-0446) can detect and drop stale responses
// before they overwrite newer state.
let searchBoatListingsGeneration = 0;

// Per-store AbortController for the in-flight `searchBoatListings` request.
// When a new search fires we abort the previous one so a stale `query=`-less
// response cannot win the race against a fresher filtered request. The
// generation counter still guards state mutation, but the abort frees the
// network slot and prevents an in-flight cached-GET hit from masquerading
// as a fresh response in the dedupe layer (T-0446).
let searchBoatListingsAbort: AbortController | null = null;

// Monotonic counter for `loadFavorites` invocations. A GET response that
// resolves after a more-recent `toggleFavorite` write must not stomp the
// optimistic state — drop stale completions whose generation no longer
// matches.
let loadFavoritesGeneration = 0;

// TTL + in-flight coalescing for `loadFavorites` (T-0417). The id-mirror
// load is fired by AppNavbar, boat-listings, boat-listing detail, and
// comparison pages — each on mount. Without a TTL guard, every navigation
// in the same window re-hits `/api/favorites?page=1&pageSize=20` even
// when the data is unchanged. Writes invalidate the stamp via
// `invalidateLoadFavoritesCache()` (called from `toggleFavorite` /
// `bulkUpdateStatus`); reads within the TTL window short-circuit.
const LOAD_FAVORITES_TTL_MS = 30_000;
let loadFavoritesLastAt: number | null = null;
let loadFavoritesInflight: Promise<unknown> | null = null;
function invalidateLoadFavoritesCache(): void {
  loadFavoritesLastAt = null;
}

interface FavoriteIdShape {
  boatId?: number | string;
  id?: number | string;
  status?: unknown;
  interestStatus?: unknown;
}

function extractBoatId(favorite: FavoriteIdShape): string {
  const id = favorite.boatId ?? favorite.id;
  if (id === undefined || id === null) return '';
  return String(id);
}

function extractFavoriteStatus(favorite: FavoriteIdShape): InterestStatusValue | null {
  const raw = favorite.status ?? favorite.interestStatus;
  if (raw === undefined || raw === null) return null;
  return toInterestStatus(raw);
}

interface BoatState {
  boats: BoatListing[];
  searchResult: BoatListingSearchResult | null;
  selectedBoat: BoatListing | null;
  favoriteBoats: string[];
  favoriteStatusMap: Record<string, InterestStatusValue>;
  filters: BoatListingSearchRequest;
  loading: boolean;
  favoritesLoading: boolean;
  error: string | null;
  lastFetch: Date | null;
}

const initialState: BoatState = {
  boats: [],
  searchResult: null,
  selectedBoat: null,
  favoriteBoats: [],
  favoriteStatusMap: {},
  filters: {
    page: 1,
    pageSize: 20,
    sortBy: 'updated',
    sortDirection: 'desc'
  },
  loading: false,
  favoritesLoading: false,
  error: null,
  lastFetch: null
};

function createBoatStore() {
  let state = $state<BoatState>(initialState);
  const favoriteInProgress = new Set<number>();

  // Wire up bulk store -> boatStore listing-id mirror so a successful
  // payload load keeps `favoriteBoats` accurate without an extra fetch.
  boatFavoritesBulkStore.setListingIdMirror((ids: string[]) => {
    state.favoriteBoats = ids;
  });

  return {
    // ---------- Boat Listings ----------
    get boatListings() { return state.boats || []; },
    get searchResult() { return state.searchResult; },
    get selectedBoat() { return state.selectedBoat; },
    get favoriteBoats() { return state.favoriteBoats || []; },
    get favoritesCount() { return (state.favoriteBoats || []).length; },
    get totalCount() { return state.searchResult?.totalCount || 0; },
    get filters() { return state.filters; },
    get loading() { return state.loading; },
    get favoritesLoading() { return state.favoritesLoading || boatFavoritesBulkStore.loading; },
    get error() { return state.error ?? boatModelsStore.error; },
    get lastFetch() { return state.lastFetch; },

    getFavoriteStatus(boatId: number | string): InterestStatusValue | null {
      const key = String(boatId);
      const val = state.favoriteStatusMap?.[key];
      return val === undefined ? null : val;
    },
    setFavoriteStatus(boatId: number | string, status: InterestStatusValue) {
      const key = String(boatId);
      state.favoriteStatusMap = { ...state.favoriteStatusMap, [key]: status };
    },

    // ---------- Comparison facade (-> boatComparisonStore) ----------
    get comparisonBoats() { return boatComparisonStore.listings; },
    get comparisonBoatModels() { return boatComparisonStore.models; },
    addToComparison(boat: BoatListing) { boatComparisonStore.addListing(boat); },
    removeFromComparison(boatId: number | string) { boatComparisonStore.removeListing(boatId); },
    clearComparison() { boatComparisonStore.clearListings(); },
    addToBoatModelComparison(boat: Boat) { boatComparisonStore.addModel(boat); },
    removeFromBoatModelComparison(boatId: number | string) { boatComparisonStore.removeModel(boatId); },
    clearBoatModelComparison() { boatComparisonStore.clearModels(); },

    // ---------- Boat Models facade (-> boatModelsStore) ----------
    get boatDesigns() { return boatModelsStore.boatModels; },
    get boatModelsSearchResult() { return boatModelsStore.searchResult; },
    get selectedBoatModel() { return boatModelsStore.selectedBoatModel; },
    get favoriteBoatModels() { return boatModelsStore.favoriteBoatModels; },
    get boatModelsFilters() { return boatModelsStore.filters; },
    get boatModelsTotalCount() { return boatModelsStore.totalCount; },
    searchBoatModels(filters: BoatSearchRequest = {}) { return boatModelsStore.search(filters); },
    loadBoat(id: number) { return boatModelsStore.load(id); },
    updateBoatModelsFilters(newFilters: Partial<BoatSearchRequest>) { boatModelsStore.updateFilters(newFilters); },
    clearBoatModelsFilters() { boatModelsStore.clearFilters(); },
    updateBoatFilters(newFilters: Partial<BoatSearchRequest>) { boatModelsStore.updateFilters(newFilters); },
    clearBoatFilters() { boatModelsStore.clearFilters(); },
    loadFavoriteBoatModels() { return boatModelsStore.loadFavorites(); },
    setFavoriteBoatModels(favoriteIds: string[]) { boatModelsStore.setFavorites(favoriteIds); },
    toggleBoatModelFavorite(boatId: number | string) { return boatModelsStore.toggleFavorite(boatId); },
    loadInitialSpecsData() { return boatModelsStore.loadInitial(); },

    // ---------- Favorites payload + bulk-status facade (-> boatFavoritesBulkStore) ----------
    get favoriteListings() { return boatFavoritesBulkStore.listings; },
    get favoriteListingsTotal() { return boatFavoritesBulkStore.listingsTotal; },
    get favoriteModels() { return boatFavoritesBulkStore.models; },
    get favoriteModelsTotal() { return boatFavoritesBulkStore.modelsTotal; },
    get favoritesLastLoadedAt() { return boatFavoritesBulkStore.lastLoadedAt; },
    get bulkRunning() { return boatFavoritesBulkStore.bulkRunning; },
    get bulkStatus() { return boatFavoritesBulkStore.bulkStatus; },
    get bulkItems() { return boatFavoritesBulkStore.bulkItems; },
    get bulkFailed() { return boatFavoritesBulkStore.bulkFailed; },
    get bulkLastRunAt() { return boatFavoritesBulkStore.bulkLastRunAt; },
    loadFavoritePayloads(options?: { force?: boolean; pageSize?: number }) {
      return boatFavoritesBulkStore.load(options);
    },
    invalidateFavoritePayloads() { boatFavoritesBulkStore.invalidate(); },
    bulkUpdateStatus(boatIds: number[], status: InterestStatusValue): Promise<BulkStatusRunResult> {
      return boatFavoritesBulkStore.bulkUpdateStatus(boatIds, status);
    },
    retryFailedBulk(): Promise<BulkStatusRunResult> {
      return boatFavoritesBulkStore.retryFailed();
    },
    clearBulkFailed() { boatFavoritesBulkStore.clearFailed(); },

    // ---------- Boat Listings Actions ----------
    //
    // T-0446: concurrent searchBoatListings invocations (layout bootstrap
    // racing a page's filtered fetch) must not let an older response
    // overwrite newer state. The generation counter discards any response
    // not from the most recent invocation.
    async searchBoatListings(filters: BoatListingSearchRequest = {}) {
      // Cancel any in-flight listings fetch — a new search supersedes the
      // previous one, and an in-flight stale request must not deliver its
      // response into either our store or the apiService GET dedupe cache.
      if (searchBoatListingsAbort) {
        searchBoatListingsAbort.abort();
      }
      const controller = new AbortController();
      searchBoatListingsAbort = controller;

      const generation = ++searchBoatListingsGeneration;
      state.loading = true;
      state.error = null;
      boatModelsStore.clearError();

      try {
        const requestFilters: BoatListingSearchRequest = {
          page: filters.page ?? 1,
          pageSize: filters.pageSize ?? 20,
          sortBy: filters.sortBy ?? 'updated',
          sortDirection: filters.sortDirection ?? 'desc',
          ...filters
        };
        // Canonical paged-list consumer (T-0677 + W6-7). getPaged unwraps the
        // ApiResponse envelope, surfaces failures as ApiError, and forwards
        // array params as repeated `key=v1&key=v2` so multi-select filters
        // (makes, hullMaterials, ...) preserve every value on the wire.
        const paged = await apiService.getPaged<BoatListing>(
          '/api/listings',
          requestFilters as unknown as Record<string, string | number | boolean | string[] | number[] | undefined | null>,
          { signal: controller.signal }
        );

        const items = paged.items ?? [];

        const result: BoatListingSearchResult = {
          boats: items,
          totalCount: paged.totalCount ?? 0,
          totalPages: paged.totalPages ?? 1,
          currentPage: paged.page ?? 1,
          filters: requestFilters
        };

        if (generation !== searchBoatListingsGeneration) return result;

        state.searchResult = result;
        state.boats = result.boats;
        state.filters = requestFilters;
        state.lastFetch = new Date();
        return result;
      } catch (error) {
        // Aborted requests are an expected outcome of a superseding search —
        // not a user-visible failure. Swallow silently; the newer search
        // owns the loading + error state.
        const isAbort =
          (error instanceof DOMException && error.name === 'AbortError') ||
          controller.signal.aborted;
        if (isAbort) throw error;
        if (generation !== searchBoatListingsGeneration) throw error;
        const errorMessage = error instanceof Error ? error.message : 'Search failed';
        state.error = errorMessage;
        notifications.add({ type: 'error', title: 'Search failed', message: errorMessage });
        throw error;
      } finally {
        if (generation === searchBoatListingsGeneration) {
          state.loading = false;
          if (searchBoatListingsAbort === controller) {
            searchBoatListingsAbort = null;
          }
        }
      }
    },

    // Cancel any in-flight searchBoatListings fetch. Pages that kick off a
    // large listings load in onMount must call this from onDestroy so a
    // nav-away mid-load cancels the request instead of mutating an unmounted
    // store (per the frontend onMount-abort convention).
    abortBoatListingsSearch() {
      if (searchBoatListingsAbort) {
        searchBoatListingsAbort.abort();
        searchBoatListingsAbort = null;
      }
    },

    async loadBoatListing(id: number) {
      state.loading = true;
      state.error = null;
      try {
        const response = await apiService.getBoatListing(id);
        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load boat listing');
        }
        state.selectedBoat = response.data;
        return response.data;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load boat listing';
        state.error = errorMessage;
        notifications.add({ type: 'error', title: 'Load Error', message: errorMessage });
        throw error;
      } finally {
        state.loading = false;
      }
    },

    /**
     * Loads the user's favorite boat listing IDs and per-boat interest
     * status into `favoriteBoats` + `favoriteStatusMap`. Components gate
     * "is this boat favorited?" off `favoriteBoats.includes(id)`.
     *
     * TTL-guarded (T-0417): concurrent callers share the in-flight
     * promise; subsequent calls within the TTL window short-circuit.
     * Pass `force: true` to bypass the cache after a write.
     */
    async loadFavorites(options?: { force?: boolean }) {
      const force = options?.force === true;
      const now = Date.now();
      if (
        !force &&
        loadFavoritesLastAt !== null &&
        now - loadFavoritesLastAt < LOAD_FAVORITES_TTL_MS
      ) {
        return [];
      }
      if (loadFavoritesInflight) {
        return loadFavoritesInflight as Promise<FavoriteBoatDto[]>;
      }

      const generation = ++loadFavoritesGeneration;
      state.favoritesLoading = true;
      const inflight = (async () => {
        try {
          const response = await apiService.getFavorites();
          if (!response.success || !response.data) {
            throw new Error(response.error || 'Failed to load favorites');
          }

          const items = Array.isArray(response.data.items) ? response.data.items : [];

          const favoriteIds: string[] = [];
          const statusMap: Record<string, InterestStatusValue> = {};
          for (const favorite of items) {
            const id = extractBoatId(favorite);
            if (!id) continue;
            favoriteIds.push(id);
            const status = extractFavoriteStatus(favorite);
            if (status !== null) statusMap[id] = status;
          }

          if (generation !== loadFavoritesGeneration) return items;

          state.favoriteBoats = favoriteIds;
          state.favoriteStatusMap = statusMap;
          // Stamp the TTL only on a fresh success; a stale completion
          // (superseded by a write) must not extend the cache window.
          loadFavoritesLastAt = Date.now();
          return items;
        } catch (e) {
          log.debug('loadFavorites failed; resetting favorites state', { error: e });
          if (generation !== loadFavoritesGeneration) return [];
          state.favoriteBoats = [];
          state.favoriteStatusMap = {};
          return [];
        } finally {
          if (generation === loadFavoritesGeneration) state.favoritesLoading = false;
        }
      })();
      loadFavoritesInflight = inflight;
      try {
        return await inflight;
      } finally {
        if (loadFavoritesInflight === inflight) {
          loadFavoritesInflight = null;
        }
      }
    },

    setFavoriteBoats(favoriteIds: string[]) { state.favoriteBoats = favoriteIds; },
    setBoats(boats: BoatListing[]) { state.boats = boats || []; },

    /**
     * Apply a cross-tab favorite mutation received from SignalR (W6-5). The
     * other tab's local state is already up to date — this reconciles the
     * receiving tab's id mirror and invalidates the bulk-store TTL so the
     * next page mount refetches the rich payloads. We don't fetch here
     * because the receiver may not have any UI mounted that needs the full
     * payload; the next consumer's load() pays for the fetch.
     */
    applyRemoteFavoriteUpdate(boatListingId: number, action: 'added' | 'removed' | 'status') {
      if (!Number.isFinite(boatListingId) || boatListingId <= 0) return;
      const boatIdStr = boatListingId.toString();
      const isFavoriteLocally = state.favoriteBoats.includes(boatIdStr);

      if (action === 'added' && !isFavoriteLocally) {
        state.favoriteBoats = [...state.favoriteBoats, boatIdStr];
      } else if (action === 'removed' && isFavoriteLocally) {
        state.favoriteBoats = state.favoriteBoats.filter((id) => id !== boatIdStr);
        const { [boatIdStr]: _, ...rest } = state.favoriteStatusMap;
        state.favoriteStatusMap = rest;
      }
      // 'status' is a state change with no id-membership delta — leave the
      // mirror alone and let the next paged refetch reconcile the new
      // InterestStatus.

      // Bump generation + invalidate caches so any subsequent loadFavorites
      // call hits the server instead of serving the now-stale snapshot.
      loadFavoritesGeneration++;
      invalidateLoadFavoritesCache();
      boatFavoritesBulkStore.invalidate();
    },

    async toggleFavorite(boatId: number | string) {
      const boatIdNum = typeof boatId === 'string' ? parseInt(boatId, 10) : boatId;
      if (favoriteInProgress.has(boatIdNum)) return;
      favoriteInProgress.add(boatIdNum);
      try {
        const boatIdStr = boatId.toString();
        const isFavorite = state.favoriteBoats.includes(boatIdStr);
        const response = isFavorite
          ? await apiService.removeFromFavorites(boatIdNum)
          : await apiService.addToFavorites(boatIdNum);

        if (!response.success) {
          throw new Error(response.error || 'Failed to update favorites');
        }

        // Bump the loadFavorites generation so any in-flight GET /api/favorites
        // (e.g. fired from a page-mount $effect that resolves AFTER this write)
        // is dropped on completion instead of stomping the optimistic state with
        // pre-toggle data. Without this, the detail-page favorite button can
        // flicker back to its old state because the page's loadFavorites() fires
        // concurrently with the user's click.
        loadFavoritesGeneration++;
        // Invalidate the TTL window so the next mount-time loadFavorites
        // re-fetches rather than serving the pre-toggle cached snapshot.
        invalidateLoadFavoritesCache();

        state.favoriteBoats = isFavorite
          ? state.favoriteBoats.filter(id => id !== boatIdStr)
          : [...state.favoriteBoats, boatIdStr];

        if (isFavorite) {
          const { [boatIdStr]: _, ...rest } = state.favoriteStatusMap;
          state.favoriteStatusMap = rest;
        } else {
          state.favoriteStatusMap = { ...state.favoriteStatusMap, [boatIdStr]: 0 /* Watching */ };
        }

        // Invalidate the bulk-store TTL so any subsequent payload load
        // re-fetches instead of serving its cached snapshot (which would
        // not reflect this write).
        boatFavoritesBulkStore.invalidate();

        const boat = state.boats.find(b => b.id === boatIdNum);
        const boatLabel = boat ? `${boat.year ?? ''} ${boat.make ?? ''} ${boat.model ?? ''}`.trim() : `Boat #${boatIdNum}`;
        notifications.add({
          type: 'success',
          title: isFavorite ? 'Removed from Favorites' : 'Added to Favorites',
          message: isFavorite
            ? `${boatLabel} removed from your favorites`
            : `${boatLabel} added to your favorites`
        });

        if (!isFavorite) {
          const usage = subscriptionStore.usage;
          if (usage && usage.maxFavorites > 0) {
            const newUsed = (usage.favoritesUsed ?? 0) + 1;
            const threshold = usage.maxFavorites * 0.9;
            if (newUsed >= threshold && newUsed < usage.maxFavorites) {
              notifications.add({
                type: 'warning',
                title: 'Favorites Limit Warning',
                message: 'You are approaching your favorites limit',
                duration: 5000
              });
            }
          }
          subscriptionStore.fetchUsage();
        }
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to update favorites';
        notifications.add({
          type: 'error',
          title: 'Favorite Error',
          message: errorMessage.includes('already in favorites')
            ? 'This boat is already in your favorites'
            : 'Failed to update favorites. Please try again.'
        });
      } finally {
        favoriteInProgress.delete(boatIdNum);
      }
    },

    updateFilters(newFilters: Partial<BoatListingSearchRequest>) {
      state.filters = { ...state.filters, ...newFilters };
    },
    clearFilters() {
      state.filters = { page: 1, pageSize: 20, sortBy: 'updated', sortDirection: 'desc' };
    },
    updateListingFilters(newFilters: Partial<BoatListingSearchRequest>) {
      state.filters = { ...state.filters, ...newFilters };
    },

    /**
     * Bootstrap data the layout needs for any authenticated route: favorites
     * (drives the navbar badge + per-card heart state) and nothing else.
     *
     * T-0446: this used to also fire an unfiltered `searchBoatListings()`,
     * which raced the per-page filtered fetch (e.g. /app/boat-listings) and
     * routinely won — overwriting `?query=NotARealMake` results with the
     * whole catalog. Listings are now the responsibility of the route that
     * owns the listings view; `/app/boat-listings`, `/app/globe`, and the
     * public `/boat-listings` page each call `searchBoatListings()` with
     * their own filter set in `onMount`.
     */
    async loadInitialData() {
      try {
        await this.loadFavorites();
      } catch (e) {
        log.debug('loadInitialData failed (errors propagated to state by child calls)', { error: e });
      }
    },

    selectBoat(boat: BoatListing) { state.selectedBoat = boat; },
    clearSelection() { state.selectedBoat = null; },
    clearError() { state.error = null; boatModelsStore.clearError(); },
    setSelectedBoat(boat: BoatListing) { state.selectedBoat = boat; },

    setPagination(pagination: { total: number; page: number; pageSize: number; totalPages: number }) {
      if (state.searchResult) {
        state.searchResult = {
          ...state.searchResult,
          totalCount: pagination.total,
          currentPage: pagination.page,
          totalPages: pagination.totalPages
        };
      }
    },

    addBoat(boat: BoatListing) {
      const idx = state.boats.findIndex(b => b.id === boat.id);
      if (idx === -1) {
        state.boats = [boat, ...state.boats];
        if (state.searchResult) {
          state.searchResult = {
            ...state.searchResult,
            boats: [boat, ...state.searchResult.boats],
            totalCount: state.searchResult.totalCount + 1
          };
        }
      } else {
        state.boats[idx] = boat;
        if (state.searchResult) {
          const sIdx = state.searchResult.boats.findIndex(b => b.id === boat.id);
          if (sIdx !== -1) state.searchResult.boats[sIdx] = boat;
        }
      }
    },

    updateBoatPrice(boatId: number, newPrice: number) {
      const stamp = new Date().toISOString();
      const idx = state.boats.findIndex(b => b.id === boatId);
      if (idx !== -1) {
        state.boats[idx] = { ...state.boats[idx], price: newPrice, lastUpdatedDate: stamp };
      }
      if (state.searchResult) {
        const sIdx = state.searchResult.boats.findIndex(b => b.id === boatId);
        if (sIdx !== -1) {
          state.searchResult.boats[sIdx] = { ...state.searchResult.boats[sIdx], price: newPrice, lastUpdatedDate: stamp };
        }
      }
      if (state.selectedBoat && state.selectedBoat.id === boatId) {
        state.selectedBoat = { ...state.selectedBoat, price: newPrice, lastUpdatedDate: stamp };
      }
    },

    removeBoat(boatId: number) {
      state.boats = state.boats.filter(b => b.id !== boatId);
      if (state.searchResult) {
        state.searchResult = {
          ...state.searchResult,
          boats: state.searchResult.boats.filter(b => b.id !== boatId),
          totalCount: Math.max(0, state.searchResult.totalCount - 1)
        };
      }
      if (state.selectedBoat && state.selectedBoat.id === boatId) state.selectedBoat = null;
      state.favoriteBoats = state.favoriteBoats.filter(id => id !== boatId.toString());
    },

    setSearchResults(results: { boats: BoatListing[]; totalCount: number; currentPage: number; totalPages: number; pageSize?: number }) {
      state.searchResult = {
        boats: results.boats,
        totalCount: results.totalCount,
        totalPages: results.totalPages,
        currentPage: results.currentPage,
        filters: state.filters
      };
      state.boats = results.boats;
      state.loading = false;
      state.lastFetch = new Date();
    },

    /**
     * Reset all cached boat/favorite state (and the merged sibling stores).
     * Idempotent — safe on logout even when state is already empty.
     */
    reset() {
      state = { ...initialState };
      favoriteInProgress.clear();
      invalidateLoadFavoritesCache();
      loadFavoritesInflight = null;
      boatModelsStore.reset();
      boatComparisonStore.reset();
      boatFavoritesBulkStore.reset();
    },
  };
}

export const boatStore = createBoatStore();

export const getBoatListings = () => boatStore.boatListings;
export const getFavoriteBoatModels = () => boatStore.favoriteBoatModels;
