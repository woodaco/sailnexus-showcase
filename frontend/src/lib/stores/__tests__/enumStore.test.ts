import { apiService } from '$lib/services/apiService';
import type { EnumDefinition } from '../enumStore.svelte';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getEnumMetadata: vi.fn(),
  },
}));

const mockedGetEnumMetadata = apiService.getEnumMetadata as ReturnType<typeof vi.fn>;

const sampleDefinitions: EnumDefinition[] = [
  {
    name: 'HullMaterial',
    values: [
      { name: 'Fiberglass', intValue: 0, serializedName: 'fiberglass' },
      { name: 'Wood', intValue: 1, serializedName: 'wood' },
      { name: 'Aluminum', intValue: 2, serializedName: 'aluminum' },
    ],
  },
  {
    name: 'RigType',
    values: [
      { name: 'Sloop', intValue: 0, serializedName: 'sloop' },
      { name: 'Ketch', intValue: 1, serializedName: 'ketch' },
      { name: 'Cutter', intValue: 2, serializedName: 'cutter' },
    ],
  },
  {
    name: 'ListingStatus',
    values: [
      { name: 'Active', intValue: 0, serializedName: 'active' },
      { name: 'Sold', intValue: 1, serializedName: 'sold' },
      { name: 'Expired', intValue: 2, serializedName: 'expired' },
    ],
  },
];

// Because enumStore is a module-level singleton with $state, we need to
// re-import it fresh for each test to avoid state leaking between tests.
async function freshEnumStore() {
  // Reset the module registry for this specific module so we get a new instance
  vi.resetModules();
  const mod = await import('../enumStore.svelte');
  return mod.enumStore;
}

describe('EnumStore', () => {
  describe('initial state', () => {
    it('should start with empty definitions', async () => {
      const store = await freshEnumStore();
      expect(store.definitions).toEqual([]);
    });

    it('should start with loaded = false', async () => {
      const store = await freshEnumStore();
      expect(store.loaded).toBe(false);
    });

    it('should start with loading = false', async () => {
      const store = await freshEnumStore();
      expect(store.loading).toBe(false);
    });

    it('should start with error = null', async () => {
      const store = await freshEnumStore();
      expect(store.error).toBeNull();
    });
  });

  describe('loadEnums', () => {
    it('should populate definitions on successful load', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });

      await store.loadEnums();

      expect(store.definitions).toEqual(sampleDefinitions);
      expect(store.loaded).toBe(true);
      expect(store.loading).toBe(false);
      expect(store.error).toBeNull();
    });

    it('should set loading to true during the request', async () => {
      const store = await freshEnumStore();
      let capturedLoading = false;
      mockedGetEnumMetadata.mockImplementationOnce(async () => {
        // At this point loading should be true
        capturedLoading = store.loading;
        return { success: true, data: sampleDefinitions };
      });

      await store.loadEnums();

      expect(capturedLoading).toBe(true);
      // After completion, loading should be false again
      expect(store.loading).toBe(false);
    });

    it('should set loading to false after completion even on success', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });

      await store.loadEnums();

      expect(store.loading).toBe(false);
    });

    it('should guard against double-load when already loaded', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });

      await store.loadEnums();
      expect(mockedGetEnumMetadata).toHaveBeenCalledTimes(1);

      // Second call should be a no-op
      await store.loadEnums();
      expect(mockedGetEnumMetadata).toHaveBeenCalledTimes(1);
    });

    it('should guard against concurrent loads when loading is in progress', async () => {
      const store = await freshEnumStore();
      let resolveFirst: (val: unknown) => void;
      const firstCallPromise = new Promise((resolve) => {
        resolveFirst = resolve;
      });
      mockedGetEnumMetadata.mockImplementationOnce(() => firstCallPromise);

      // Start first load (don't await)
      const firstLoad = store.loadEnums();

      // Immediately try second load - should be blocked by loading guard
      const secondLoad = store.loadEnums();

      // Resolve the first call
      resolveFirst!({ success: true, data: sampleDefinitions });
      await firstLoad;
      await secondLoad;

      expect(mockedGetEnumMetadata).toHaveBeenCalledTimes(1);
    });

    it('should handle API error response with error message', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: false,
        error: 'Server returned 500',
      });

      await store.loadEnums();

      expect(store.error).toBe('Server returned 500');
      expect(store.loaded).toBe(false);
      expect(store.loading).toBe(false);
      expect(store.definitions).toEqual([]);
    });

    it('should handle API error response without error message', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: false,
      });

      await store.loadEnums();

      expect(store.error).toBe('Failed to load enum metadata');
      expect(store.loaded).toBe(false);
    });

    it('should handle thrown Error during API call', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockRejectedValueOnce(new Error('Network failure'));

      await store.loadEnums();

      expect(store.error).toBe('Network failure');
      expect(store.loaded).toBe(false);
      expect(store.loading).toBe(false);
    });

    it('should handle thrown non-Error during API call', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockRejectedValueOnce('something broke');

      await store.loadEnums();

      expect(store.error).toBe('Failed to load enum metadata');
      expect(store.loaded).toBe(false);
      expect(store.loading).toBe(false);
    });

    it('should set loading to false after error', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockRejectedValueOnce(new Error('fail'));

      await store.loadEnums();

      expect(store.loading).toBe(false);
    });

    it('should clear previous error on new load attempt', async () => {
      const store = await freshEnumStore();
      // First load fails
      mockedGetEnumMetadata.mockRejectedValueOnce(new Error('first error'));
      await store.loadEnums();
      expect(store.error).toBe('first error');

      // Since loaded is false but loading is false, we can attempt another load.
      // The guard only checks loaded || loading, so a failed load allows retry.
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      expect(store.error).toBeNull();
      expect(store.loaded).toBe(true);
    });
  });

  describe('getValues', () => {
    it('should return serialized names for a known enum', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      const values = store.getValues('HullMaterial');
      expect(values).toEqual(['fiberglass', 'wood', 'aluminum']);
    });

    it('should return empty array for unknown enum', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      const values = store.getValues('NonExistentEnum');
      expect(values).toEqual([]);
    });

    it('should return empty array when definitions are not loaded', async () => {
      const store = await freshEnumStore();
      const values = store.getValues('HullMaterial');
      expect(values).toEqual([]);
    });
  });

  describe('getOptions', () => {
    it('should return value/label pairs for a known enum', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      const options = store.getOptions('RigType');
      expect(options).toEqual([
        { value: 'sloop', label: 'Sloop' },
        { value: 'ketch', label: 'Ketch' },
        { value: 'cutter', label: 'Cutter' },
      ]);
    });

    it('should return empty array for unknown enum', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      const options = store.getOptions('UnknownEnum');
      expect(options).toEqual([]);
    });

    it('should return empty array when not loaded', async () => {
      const store = await freshEnumStore();
      const options = store.getOptions('HullMaterial');
      expect(options).toEqual([]);
    });
  });

  describe('getLabel', () => {
    it('should return display name for a known enum value', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      expect(store.getLabel('HullMaterial', 'fiberglass')).toBe('Fiberglass');
      expect(store.getLabel('HullMaterial', 'wood')).toBe('Wood');
      expect(store.getLabel('ListingStatus', 'active')).toBe('Active');
    });

    it('should return the raw value for unknown enum value', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      expect(store.getLabel('HullMaterial', 'carbon_fiber')).toBe('carbon_fiber');
    });

    it('should return the raw value for unknown enum name', async () => {
      const store = await freshEnumStore();
      mockedGetEnumMetadata.mockResolvedValueOnce({
        success: true,
        data: sampleDefinitions,
      });
      await store.loadEnums();

      expect(store.getLabel('NonExistent', 'fiberglass')).toBe('fiberglass');
    });

    it('should return the raw value when definitions are not loaded', async () => {
      const store = await freshEnumStore();
      expect(store.getLabel('HullMaterial', 'fiberglass')).toBe('fiberglass');
    });
  });
});
