/**
 * Favorites store — canonical entry point for the user's favorited
 * listings and models on the dashboard, the boat-listings sidebar, and
 * the user menu.
 *
 * This is a thin facade over the underlying `boatFavoritesBulkStore`
 * (display payloads + bulk-status updates) and `boatStore` (id mirror
 * + toggle/optimistic-update flow). The facade exists so consumers can
 * import a single `favoritesStore` symbol with a stable surface even
 * though the implementation is split across two stores for legacy
 * reasons (see boatFavoritesBulkStore Phase F2 extraction notes).
 *
 * Per T-0106: dashboard widgets must NOT call `apiService.getFavorites`
 * directly. They must subscribe to this store and trigger loads via
 * `favoritesStore.load({ pageSize })`. The store's 30s TTL guard +
 * single in-flight promise collapses multi-panel mounts into one
 * round-trip pair.
 */
import { boatStore } from './boatStore.svelte';
import { boatFavoritesBulkStore } from './boatFavoritesBulkStore.svelte';
import type { FavoriteBoatDto, FavoriteBoatModelDto } from '../types/boat';

export interface FavoritesLoadOptions {
  /** Bypass the TTL guard — call after a write that needs a fresh server view. */
  force?: boolean;
  /**
   * Max page size for the favorites fetch. Smaller-pagesize widgets
   * (e.g. FavoritesMini wanting only 8) should call `load({ pageSize: 20 })`
   * and slice locally; never re-fetch with a different pageSize.
   */
  pageSize?: number;
}

export const favoritesStore = {
  /** All favorited listings the user has on file (paginated, page 1). */
  get listings(): FavoriteBoatDto[] {
    return boatStore.favoriteListings;
  },
  /** Server-reported total favorite listing count (independent of pageSize). */
  get listingsTotal(): number {
    return boatStore.favoriteListingsTotal;
  },
  /** All favorited boat models (paginated, page 1). */
  get models(): FavoriteBoatModelDto[] {
    return boatStore.favoriteModels;
  },
  get modelsTotal(): number {
    return boatStore.favoriteModelsTotal;
  },
  /** ID-only mirror used by isFavorited() gates on cards. */
  get favoriteBoatIds(): string[] {
    return boatStore.favoriteBoats;
  },
  /** True while the canonical pair-fetch is in flight. */
  get loading(): boolean {
    return boatFavoritesBulkStore.loading;
  },
  /** Epoch ms of the last successful pair-fetch; null until first load. */
  get lastLoadedAt(): number | null {
    return boatFavoritesBulkStore.lastLoadedAt;
  },

  /**
   * Load (or re-use cached) favorites display payloads. Idempotent within
   * the 30s TTL; concurrent calls share the same in-flight promise.
   */
  async load(options?: FavoritesLoadOptions): Promise<void> {
    await boatStore.loadFavoritePayloads(options);
  },

  /**
   * Force the next `load()` call to refetch immediately. Call after a
   * favorite toggle / status update that needs a fresh server view.
   */
  invalidate(): void {
    boatFavoritesBulkStore.invalidate();
  },

  /** Toggle favorite state on a single listing; optimistic update. */
  async toggleListing(boatId: number | string): Promise<void> {
    await boatStore.toggleFavorite(boatId);
  },

  /** Toggle favorite state on a boat model. */
  async toggleModel(boatId: number | string): Promise<void> {
    await boatStore.toggleBoatModelFavorite(boatId);
  },

  /** True iff the given boat id is in the favorited-listing mirror. */
  isFavorited(boatId: number | string): boolean {
    return boatStore.favoriteBoats.includes(boatId.toString());
  },
};

export type FavoritesStore = typeof favoritesStore;
