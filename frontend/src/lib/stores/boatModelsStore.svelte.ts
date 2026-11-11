/**
 * Boat models store — owns boat model (design/spec) state: search,
 * pagination, detail, favorites IDs. Extracted from the original
 * boatStore as part of Phase F2 store consolidation.
 *
 * The boatStore re-exports the surface here as a facade so existing call
 * sites (`boatStore.boatDesigns`, `boatStore.searchBoatModels`,
 * `boatStore.toggleBoatModelFavorite`, etc.) continue to work unchanged.
 */
import { notifications } from './toastStore.svelte';
import { apiService } from '../services/apiService';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('BoatModelsStore');
import type {
  Boat,
  BoatSearchRequest,
  BoatSearchResult
} from '../types/boat';

function extractBoatId(favorite: { boatId?: number | string; id?: number | string }): string {
  const id = favorite.boatId ?? favorite.id;
  if (id === undefined || id === null) return '';
  return String(id);
}

interface BoatModelsState {
  boatModels: Boat[];
  searchResult: BoatSearchResult | null;
  selectedBoatModel: Boat | null;
  favoriteBoatModels: string[];
  filters: BoatSearchRequest;
  loading: boolean;
  favoritesLoading: boolean;
  error: string | null;
  lastFetch: Date | null;
}

const initialState: BoatModelsState = {
  boatModels: [],
  searchResult: null,
  selectedBoatModel: null,
  favoriteBoatModels: [],
  filters: { page: 1, pageSize: 20 },
  loading: false,
  favoritesLoading: false,
  error: null,
  lastFetch: null
};

// TTL + in-flight coalescing for `loadFavorites` (T-0417). Both the
// AppNavbar (mounted in the /app layout) and the /app/favorites page
// fire this on mount, and each navigation between /app routes
// re-mounted the navbar's onMount in some patterns. The TTL collapses
// repeat hits on `/api/favorites/models` within the window into a
// single round-trip.
const LOAD_FAVORITES_TTL_MS = 30_000;
let loadFavoritesLastAt: number | null = null;
let loadFavoritesInflight: Promise<unknown> | null = null;

function createBoatModelsStore() {
  let state = $state<BoatModelsState>(initialState);

  return {
    get boatModels() { return state.boatModels || []; },
    get searchResult() { return state.searchResult; },
    get selectedBoatModel() { return state.selectedBoatModel; },
    get favoriteBoatModels() { return state.favoriteBoatModels || []; },
    get filters() { return state.filters; },
    get totalCount() { return state.searchResult?.totalCount || 0; },
    get loading() { return state.loading; },
    get favoritesLoading() { return state.favoritesLoading; },
    get error() { return state.error; },
    get lastFetch() { return state.lastFetch; },

    async search(filters: BoatSearchRequest = {}) {
      state.loading = true;
      state.error = null;

      try {
        const mergedFilters = { ...state.filters, ...filters } as BoatSearchRequest;
        const response = await apiService.searchBoats(mergedFilters);

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Search failed');
        }

        const pagedResult = response.data;
        const items = pagedResult.items || [];

        if (!Array.isArray(items)) {
          throw new Error('Invalid search response format');
        }

        const result: BoatSearchResult = {
          boats: items,
          totalCount: pagedResult.totalCount || 0,
          totalPages: pagedResult.totalPages || 1,
          currentPage: pagedResult.page || 1,
          filters: mergedFilters
        };

        state.searchResult = result;
        state.boatModels = result.boats;
        state.filters = mergedFilters;
        state.lastFetch = new Date();

        return result;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Search failed';
        state.error = errorMessage;
        notifications.add({
          type: 'error',
          title: 'Search failed',
          message: errorMessage
        });
        throw error;
      } finally {
        state.loading = false;
      }
    },

    async load(id: number) {
      state.loading = true;
      state.error = null;

      try {
        const response = await apiService.getBoat(id);

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load boat design');
        }

        state.selectedBoatModel = response.data;
        return response.data;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load boat design';
        state.error = errorMessage;
        notifications.add({
          type: 'error',
          title: 'Load Error',
          message: errorMessage
        });
        throw error;
      } finally {
        state.loading = false;
      }
    },

    updateFilters(newFilters: Partial<BoatSearchRequest>) {
      state.filters = { ...state.filters, ...newFilters };
    },

    clearFilters() {
      state.filters = { page: 1, pageSize: 20 };
    },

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
        return loadFavoritesInflight as Promise<unknown[]>;
      }
      state.favoritesLoading = true;
      const inflight = (async () => {
        try {
          const response = await apiService.getFavoriteBoatModels();
          if (!response.success || !response.data) {
            throw new Error(response.error || 'Failed to load favorite boat models');
          }

          const items = Array.isArray(response.data.items) ? response.data.items : [];

          const favoriteIds = items
            .map((favorite) => extractBoatId(favorite))
            .filter((id) => id !== '');

          state.favoriteBoatModels = favoriteIds;
          loadFavoritesLastAt = Date.now();
          return items;
        } catch (e) {
          log.debug('Failed to load favorite boat models', { error: e });
          state.favoriteBoatModels = [];
          return [];
        } finally {
          state.favoritesLoading = false;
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

    setFavorites(favoriteIds: string[]) {
      state.favoriteBoatModels = favoriteIds;
    },

    async toggleFavorite(boatId: number | string) {
      try {
        const boatIdStr = boatId.toString();
        const isFavorite = state.favoriteBoatModels.includes(boatIdStr);
        const boatIdNum = typeof boatId === 'string' ? parseInt(boatId, 10) : boatId;

        const response = isFavorite
          ? await apiService.removeBoatModelFromFavorites(boatIdNum)
          : await apiService.addBoatModelToFavorites(boatIdNum);

        if (!response.success) {
          throw new Error(response.error || 'Failed to update favorites');
        }

        state.favoriteBoatModels = isFavorite
          ? state.favoriteBoatModels.filter(id => id !== boatIdStr)
          : [...state.favoriteBoatModels, boatIdStr];

        // Invalidate the TTL window so the next mount-time loadFavorites
        // re-fetches rather than serving the pre-toggle cached snapshot.
        loadFavoritesLastAt = null;

        notifications.add({
          type: 'success',
          title: isFavorite ? 'Removed from Favorites' : 'Added to Favorites',
          message: isFavorite ? 'Boat model removed from your favorites' : 'Boat model added to your favorites'
        });
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to update favorites';
        notifications.add({
          type: 'error',
          title: 'Favorite Error',
          message: errorMessage.includes('already in favorites')
            ? 'This boat model is already in your favorites'
            : 'Failed to update favorites. Please try again.'
        });
      }
    },

    async loadInitial() {
      try {
        await this.search();
      } catch (e) {
        log.debug('Initial load failed', { error: e });
      }
    },

    clearError() { state.error = null; },

    /** Reset all cached state. Used on logout. */
    reset() {
      state = { ...initialState };
      loadFavoritesLastAt = null;
      loadFavoritesInflight = null;
    },
  };
}

export const boatModelsStore = createBoatModelsStore();
