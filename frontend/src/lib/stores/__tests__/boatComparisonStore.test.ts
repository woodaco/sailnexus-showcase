import { describe, it, expect, beforeEach, vi } from 'vitest';
import { LocalStorageKeys } from '$lib/constants/localStorage';

// Mock the toast notifications module so tests don't depend on a DOM
// notification surface.
vi.mock('../toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: { success: vi.fn(), error: vi.fn(), warning: vi.fn(), info: vi.fn(), boat: vi.fn(), clear: vi.fn(), add: vi.fn() },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

// IMPORTANT: import the store AFTER setting up mocks so the module-level
// hydration call uses our cleared sessionStorage. We re-import inside each
// test via dynamic import so the module-level $state initializer fires
// against the freshly-prepared sessionStorage state.
async function freshStore() {
  vi.resetModules();
  return (await import('../boatComparisonStore.svelte')).boatComparisonStore;
}

function makeListing(id: number, make = 'Catalina', model = '36', year = 2010) {
  // Cast through unknown — the production type has many required fields the
  // store ignores; only id/make/model/year are read here.
  return { id, make, model, year } as unknown as Parameters<
    Awaited<ReturnType<typeof freshStore>>['addListing']
  >[0];
}

function makeModel(id: number, make = 'Catalina', model = '36') {
  return { id, make, model } as unknown as Parameters<
    Awaited<ReturnType<typeof freshStore>>['addModel']
  >[0];
}

describe('boatComparisonStore', () => {
  beforeEach(() => {
    sessionStorage.clear();
  });

  describe('initial hydration', () => {
    it('loads empty arrays when sessionStorage is empty', async () => {
      const store = await freshStore();
      expect(store.listings).toEqual([]);
      expect(store.models).toEqual([]);
    });

    it('hydrates from sessionStorage when present', async () => {
      sessionStorage.setItem(
        LocalStorageKeys.ComparisonBoats,
        JSON.stringify([{ id: 1, make: 'Beneteau', model: '40', year: 2018 }])
      );
      const store = await freshStore();
      expect(store.listings).toHaveLength(1);
      expect(store.listings[0].id).toBe(1);
    });

    it('returns empty array on malformed JSON without throwing', async () => {
      sessionStorage.setItem(LocalStorageKeys.ComparisonBoats, '{not valid');
      const store = await freshStore();
      expect(store.listings).toEqual([]);
    });

    it('returns empty array when sessionStorage value is not an array', async () => {
      sessionStorage.setItem(
        LocalStorageKeys.ComparisonBoats,
        JSON.stringify({ not: 'an array' })
      );
      const store = await freshStore();
      expect(store.listings).toEqual([]);
    });
  });

  describe('addListing', () => {
    it('adds a boat to an empty tray', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      expect(store.listings).toHaveLength(1);
      expect(store.listings[0].id).toBe(1);
    });

    it('rejects duplicates by id', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(1, 'OtherMake'));
      expect(store.listings).toHaveLength(1);
      expect(store.listings[0].make).toBe('Catalina');
    });

    it('persists to sessionStorage on add', async () => {
      const store = await freshStore();
      store.addListing(makeListing(7));
      const persisted = JSON.parse(
        sessionStorage.getItem(LocalStorageKeys.ComparisonBoats) ?? '[]'
      );
      expect(persisted).toHaveLength(1);
      expect(persisted[0].id).toBe(7);
    });

    it('caps the tray at 3 boats by sliding-window eviction', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(2));
      store.addListing(makeListing(3));
      store.addListing(makeListing(4));
      // The new boat goes to the head and the oldest is dropped.
      expect(store.listings).toHaveLength(3);
      expect(store.listings.map((b) => b.id)).toEqual([4, 3, 2]);
    });

    it('inserts new boats at the head of the tray', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(2));
      expect(store.listings.map((b) => b.id)).toEqual([2, 1]);
    });
  });

  describe('removeListing', () => {
    it('removes by numeric id', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(2));
      store.removeListing(1);
      expect(store.listings.map((b) => b.id)).toEqual([2]);
    });

    it('coerces string id to number for removal', async () => {
      const store = await freshStore();
      store.addListing(makeListing(42));
      store.removeListing('42');
      expect(store.listings).toHaveLength(0);
    });

    it('persists removal to sessionStorage', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(2));
      store.removeListing(1);
      const persisted = JSON.parse(
        sessionStorage.getItem(LocalStorageKeys.ComparisonBoats) ?? '[]'
      );
      expect(persisted.map((b: { id: number }) => b.id)).toEqual([2]);
    });
  });

  describe('clearListings', () => {
    it('empties the listings tray and persists', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addListing(makeListing(2));
      store.clearListings();
      expect(store.listings).toEqual([]);
      const persisted = JSON.parse(
        sessionStorage.getItem(LocalStorageKeys.ComparisonBoats) ?? '[]'
      );
      expect(persisted).toEqual([]);
    });
  });

  describe('models tray', () => {
    it('is independent from the listings tray', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addModel(makeModel(99));
      expect(store.listings).toHaveLength(1);
      expect(store.models).toHaveLength(1);
      expect(store.listings[0].id).toBe(1);
      expect(store.models[0].id).toBe(99);
    });

    it('caps at 3 with sliding-window eviction', async () => {
      const store = await freshStore();
      store.addModel(makeModel(1));
      store.addModel(makeModel(2));
      store.addModel(makeModel(3));
      store.addModel(makeModel(4));
      expect(store.models.map((b) => b.id)).toEqual([4, 3, 2]);
    });

    it('rejects duplicate model ids', async () => {
      const store = await freshStore();
      store.addModel(makeModel(1));
      store.addModel(makeModel(1));
      expect(store.models).toHaveLength(1);
    });
  });

  describe('reset', () => {
    it('clears both trays and removes both sessionStorage keys', async () => {
      const store = await freshStore();
      store.addListing(makeListing(1));
      store.addModel(makeModel(2));
      store.reset();
      expect(store.listings).toEqual([]);
      expect(store.models).toEqual([]);
      expect(sessionStorage.getItem(LocalStorageKeys.ComparisonBoats)).toBeNull();
      expect(sessionStorage.getItem(LocalStorageKeys.ComparisonModels)).toBeNull();
    });
  });
});
