import { favoritesStore } from '../favoritesStore.svelte';
import { boatStore } from '../boatStore.svelte';
import { boatFavoritesBulkStore } from '../boatFavoritesBulkStore.svelte';

vi.mock('../boatStore.svelte', () => ({
  boatStore: {
    loadFavoritePayloads: vi.fn(),
    toggleFavorite: vi.fn(),
    toggleBoatModelFavorite: vi.fn(),
    favoriteBoats: [],
    favoriteListings: [],
    favoriteListingsTotal: 0,
    favoriteModels: [],
    favoriteModelsTotal: 0,
    loading: false,
    lastLoadedAt: null,
  }
}));

vi.mock('../boatFavoritesBulkStore.svelte', () => ({
  boatFavoritesBulkStore: {
    load: vi.fn(),
    invalidate: vi.fn(),
    listings: [],
    listingsTotal: 0,
    models: [],
    modelsTotal: 0,
    loading: false,
    lastLoadedAt: null,
  }
}));

describe('favoritesStore', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  describe('load()', () => {
    it('delegates to boatStore.loadFavoritePayloads with the same options', async () => {
      const options = { force: true, pageSize: 10 };
      await favoritesStore.load(options);
      expect(boatStore.loadFavoritePayloads).toHaveBeenCalledWith(options);
    });

    it('delegates to boatStore.loadFavoritePayloads with undefined options', async () => {
      await favoritesStore.load();
      expect(boatStore.loadFavoritePayloads).toHaveBeenCalledWith(undefined);
    });
  });

  describe('invalidate()', () => {
    it('delegates to boatFavoritesBulkStore.invalidate', () => {
      favoritesStore.invalidate();
      expect(boatFavoritesBulkStore.invalidate).toHaveBeenCalledTimes(1);
    });
  });

  describe('toggleListing()', () => {
    it('delegates to boatStore.toggleFavorite with a numeric boatId', async () => {
      await favoritesStore.toggleListing(123);
      expect(boatStore.toggleFavorite).toHaveBeenCalledWith(123);
    });

    it('delegates to boatStore.toggleFavorite with a string boatId', async () => {
      await favoritesStore.toggleListing('abc');
      expect(boatStore.toggleFavorite).toHaveBeenCalledWith('abc');
    });
  });

  describe('toggleModel()', () => {
    it('delegates to boatStore.toggleBoatModelFavorite with a numeric boatId', async () => {
      await favoritesStore.toggleModel(456);
      expect(boatStore.toggleBoatModelFavorite).toHaveBeenCalledWith(456);
    });

    it('delegates to boatStore.toggleBoatModelFavorite with a string boatId', async () => {
      await favoritesStore.toggleModel('xyz');
      expect(boatStore.toggleBoatModelFavorite).toHaveBeenCalledWith('xyz');
    });
  });

  describe('isFavorited()', () => {
    it('returns true when boatStore.favoriteBoats contains the stringified boatId', () => {
      (boatStore as any).favoriteBoats = ['123', '456'];
      expect(favoritesStore.isFavorited(123)).toBe(true);
    });

    it('returns false when boatStore.favoriteBoats does not contain the boatId', () => {
      (boatStore as any).favoriteBoats = ['456', '789'];
      expect(favoritesStore.isFavorited(123)).toBe(false);
    });

    it('returns false when favoriteBoats is empty', () => {
      (boatStore as any).favoriteBoats = [];
      expect(favoritesStore.isFavorited(123)).toBe(false);
    });

    it('coerces numeric input to string via .toString()', () => {
      (boatStore as any).favoriteBoats = ['123'];
      // Numeric 123 → '123' via toString()
      expect(favoritesStore.isFavorited(123)).toBe(true);
      // String '123' should also match
      expect(favoritesStore.isFavorited('123')).toBe(true);
    });
  });
});
