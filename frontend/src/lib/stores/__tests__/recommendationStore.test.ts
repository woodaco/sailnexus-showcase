import { describe, it, expect, beforeEach, vi } from 'vitest';

const mockGetBoatListingFilterOptions = vi.fn();

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getBoatListingFilterOptions: (...args: unknown[]) =>
      mockGetBoatListingFilterOptions(...args)
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({
      debug: vi.fn(),
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn()
    })
  }
}));

async function freshStore() {
  vi.resetModules();
  return (await import('../recommendationStore.svelte')).recommendationQueryState;
}

describe('recommendationQueryState', () => {
  beforeEach(() => {
    mockGetBoatListingFilterOptions.mockReset();
  });

  describe('initial state', () => {
    it('starts with empty multi-select slices', async () => {
      const store = await freshStore();
      expect(store.states).toEqual([]);
      expect(store.makes).toEqual([]);
      expect(store.boatTypes).toEqual([]);
      expect(store.availableMakes).toEqual([]);
      expect(store.makesLoading).toBe(false);
    });
  });

  describe('toggle helpers', () => {
    it('toggleState adds and then removes', async () => {
      const store = await freshStore();
      store.toggleState('CA');
      expect(store.states).toEqual(['CA']);
      store.toggleState('CA');
      expect(store.states).toEqual([]);
    });

    it('toggleState dedupes additions', async () => {
      const store = await freshStore();
      store.toggleState('CA');
      store.toggleState('FL');
      expect(store.states).toEqual(['CA', 'FL']);
      store.toggleState('CA'); // remove
      expect(store.states).toEqual(['FL']);
    });

    it('toggleMake and toggleBoatType behave the same way', async () => {
      const store = await freshStore();
      store.toggleMake('Catalina');
      store.toggleMake('Beneteau');
      store.toggleBoatType('Sailboat');
      expect(store.makes).toEqual(['Catalina', 'Beneteau']);
      expect(store.boatTypes).toEqual(['Sailboat']);
      store.toggleMake('Catalina');
      expect(store.makes).toEqual(['Beneteau']);
    });
  });

  describe('reset', () => {
    it('clears every slice', async () => {
      const store = await freshStore();
      store.toggleState('CA');
      store.toggleMake('Catalina');
      store.toggleBoatType('Sailboat');
      store.reset();
      expect(store.states).toEqual([]);
      expect(store.makes).toEqual([]);
      expect(store.boatTypes).toEqual([]);
      expect(store.availableMakes).toEqual([]);
      expect(store.makesLoading).toBe(false);
    });
  });

  describe('hydrateFrom', () => {
    it('seeds states from a single string and arrays for the others', async () => {
      const store = await freshStore();
      store.hydrateFrom({
        state: 'CA',
        makes: ['Catalina', 'Beneteau'],
        boatTypes: ['Sailboat']
      });
      expect(store.states).toEqual(['CA']);
      expect(store.makes).toEqual(['Catalina', 'Beneteau']);
      expect(store.boatTypes).toEqual(['Sailboat']);
    });

    it('skips fields that are not provided (preserves existing values)', async () => {
      const store = await freshStore();
      store.toggleMake('Hunter');
      store.hydrateFrom({ state: 'FL' });
      expect(store.states).toEqual(['FL']);
      expect(store.makes).toEqual(['Hunter']);
    });

    it('replaces (not merges) makes and boatTypes when provided', async () => {
      const store = await freshStore();
      store.toggleMake('Hunter');
      store.hydrateFrom({ makes: ['Catalina'] });
      expect(store.makes).toEqual(['Catalina']);
    });
  });

  describe('loadAvailableMakes', () => {
    it('fetches once and sorts the result alphabetically', async () => {
      mockGetBoatListingFilterOptions.mockResolvedValue({
        success: true,
        data: { makes: ['Hunter', 'Beneteau', 'Catalina'] }
      });
      const store = await freshStore();
      await store.loadAvailableMakes();
      expect(store.availableMakes).toEqual(['Beneteau', 'Catalina', 'Hunter']);
      expect(mockGetBoatListingFilterOptions).toHaveBeenCalledTimes(1);
    });

    it('does not refetch on a second call (cached)', async () => {
      mockGetBoatListingFilterOptions.mockResolvedValue({
        success: true,
        data: { makes: ['Hunter'] }
      });
      const store = await freshStore();
      await store.loadAvailableMakes();
      await store.loadAvailableMakes();
      expect(mockGetBoatListingFilterOptions).toHaveBeenCalledTimes(1);
    });

    it('does not throw and leaves makes unchanged when the API throws', async () => {
      mockGetBoatListingFilterOptions.mockRejectedValue(new Error('boom'));
      const store = await freshStore();
      // Pre-populate so we can assert the failure does not blank existing values.
      // (availableMakes can only change via loadAvailableMakes; assert empty stays empty.)
      await expect(store.loadAvailableMakes()).resolves.toBeUndefined();
      expect(store.availableMakes).toEqual([]);
      expect(store.makesLoading).toBe(false);
    });

    it('does not populate makes when response.success === false', async () => {
      mockGetBoatListingFilterOptions.mockResolvedValue({ success: false });
      const store = await freshStore();
      await store.loadAvailableMakes();
      expect(store.availableMakes).toEqual([]);
    });

    it('clears makesLoading flag in finally even on success', async () => {
      mockGetBoatListingFilterOptions.mockResolvedValue({
        success: true,
        data: { makes: ['A'] }
      });
      const store = await freshStore();
      const promise = store.loadAvailableMakes();
      await promise;
      expect(store.makesLoading).toBe(false);
    });
  });
});
