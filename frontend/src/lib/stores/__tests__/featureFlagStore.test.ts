import { featureFlagStore } from '../featureFlagStore.svelte';
import * as featureFlagService from '$lib/services/featureFlagService';

const FLAG = (
  name: string,
  category: string,
  currentValue: unknown,
  defaultValue: unknown = currentValue,
  isOverridden: boolean = currentValue !== defaultValue
): import('$lib/services/featureFlagService').FeatureFlagSnapshot => ({
  name: name as import('$lib/featureFlags/keys').FeatureFlagKey,
  category,
  kind: 'Bool',
  currentValue: currentValue as any,
  defaultValue: defaultValue as any,
  isOverridden,
  description: '',
  requiresFlag: null,
  updatedAtUtc: null,
  updatedByUserName: null,
});

describe('featureFlagStore', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    featureFlagStore.flags = {};
    featureFlagStore.loading = false;
    featureFlagStore.error = null;
  });

  describe('list getter', () => {
    it('sorts flags by category then by name (localeCompare)', () => {
      featureFlagStore.flags = {
        bFlag: FLAG('bFlag', 'Beta', true),
        aFlag: FLAG('aFlag', 'Alpha', false),
        cFlag: FLAG('cFlag', 'Alpha', true),
      };

      const result = featureFlagStore.list;

      // Alpha category first (aFlag before cFlag), then Beta
      expect(result).toHaveLength(3);
      expect(result[0].name).toBe('aFlag');
      expect(result[0].category).toBe('Alpha');
      expect(result[1].name).toBe('cFlag');
      expect(result[1].category).toBe('Alpha');
      expect(result[2].name).toBe('bFlag');
      expect(result[2].category).toBe('Beta');
    });

    it('sorts a 3-flag fixture (two sharing a category, one different)', () => {
      featureFlagStore.flags = {
        zebra: FLAG('zebra', 'Zebra', true),
        alpha: FLAG('alpha', 'Alpha', false),
        beta: FLAG('beta', 'Zebra', true),
      };

      const result = featureFlagStore.list;

      expect(result).toHaveLength(3);
      // Alpha comes first (single flag)
      expect(result[0].name).toBe('alpha');
      expect(result[0].category).toBe('Alpha');
      // Zebra category: beta before zebra (localeCompare)
      expect(result[1].name).toBe('beta');
      expect(result[1].category).toBe('Zebra');
      expect(result[2].name).toBe('zebra');
      expect(result[2].category).toBe('Zebra');
    });

    it('returns empty array when no flags exist', () => {
      featureFlagStore.flags = {};
      expect(featureFlagStore.list).toEqual([]);
    });
  });

  describe('isEnabled', () => {
    it('returns true only when currentValue === true (strict equality)', () => {
      featureFlagStore.flags = {
        strictTrue: FLAG('strictTrue', 'Cat', true),
        strictFalse: FLAG('strictFalse', 'Cat', false),
        zeroValue: FLAG('zeroValue', 'Cat', 0),
        stringTrue: FLAG('stringTrue', 'Cat', 'true'),
        nullValue: FLAG('nullValue', 'Cat', null),
        emptyString: FLAG('emptyString', 'Cat', ''),
      };

      expect(featureFlagStore.isEnabled('strictTrue' as any)).toBe(true);
      expect(featureFlagStore.isEnabled('strictFalse' as any)).toBe(false);
      expect(featureFlagStore.isEnabled('zeroValue' as any)).toBe(false);
      expect(featureFlagStore.isEnabled('stringTrue' as any)).toBe(false);
      expect(featureFlagStore.isEnabled('nullValue' as any)).toBe(false);
      expect(featureFlagStore.isEnabled('emptyString' as any)).toBe(false);
    });

    it('returns false for a missing key', () => {
      featureFlagStore.flags = {};
      expect(featureFlagStore.isEnabled('nonexistent' as any)).toBe(false);
    });

    it('returns false when flag exists but currentValue is not true', () => {
      featureFlagStore.flags = {
        myFlag: FLAG('myFlag', 'Cat', false),
      };
      expect(featureFlagStore.isEnabled('myFlag' as any)).toBe(false);
    });
  });

  describe('apply', () => {
    it('merges a snapshot into flags immutably', () => {
      featureFlagStore.flags = {
        existing: FLAG('existing', 'Cat', true),
      };

      const newSnap = FLAG('newSnap', 'Cat', false);
      featureFlagStore.apply(newSnap);

      expect(featureFlagStore.flags).toHaveProperty('existing');
      expect(featureFlagStore.flags).toHaveProperty('newSnap');
      expect(featureFlagStore.flags.newSnap).toEqual(newSnap);
    });

    it('overwrites an existing flag with the same name', () => {
      featureFlagStore.flags = {
        shared: FLAG('shared', 'Cat', true),
      };

      const updated = FLAG('shared', 'Cat', false);
      featureFlagStore.apply(updated);

      expect(featureFlagStore.flags.shared).toEqual(updated);
      expect(featureFlagStore.flags.shared.currentValue).toBe(false);
    });
  });

  describe('set', () => {
    it('calls setFeatureFlag with the exact args passed', async () => {
      const mockResult = FLAG('testFlag', 'Cat', true);
      vi.spyOn(featureFlagService, 'setFeatureFlag').mockResolvedValue(mockResult);

      const result = await featureFlagStore.set('testFlag' as any, true, 'test reason');

      expect(featureFlagService.setFeatureFlag).toHaveBeenCalledWith('testFlag', true, 'test reason');
      expect(result).toBe(mockResult);
    });

    it('merges the mocked response into flags via apply', async () => {
      const mockResult = FLAG('testFlag', 'Cat', true);
      vi.spyOn(featureFlagService, 'setFeatureFlag').mockResolvedValue(mockResult);

      await featureFlagStore.set('testFlag' as any, true);

      expect(featureFlagStore.flags).toHaveProperty('testFlag');
      expect(featureFlagStore.flags.testFlag).toEqual(mockResult);
    });

    it('throws when setFeatureFlag rejects', async () => {
      vi.spyOn(featureFlagService, 'setFeatureFlag').mockRejectedValue(new Error('API down'));

      await expect(featureFlagStore.set('testFlag' as any, true)).rejects.toThrow('API down');
    });
  });

  describe('reset', () => {
    it('calls resetFeatureFlag with the exact args passed', async () => {
      const mockResult = FLAG('testFlag', 'Cat', false);
      vi.spyOn(featureFlagService, 'resetFeatureFlag').mockResolvedValue(mockResult);

      const result = await featureFlagStore.reset('testFlag' as any, 'reset reason');

      expect(featureFlagService.resetFeatureFlag).toHaveBeenCalledWith('testFlag', 'reset reason');
      expect(result).toBe(mockResult);
    });

    it('merges the mocked response into flags via apply', async () => {
      const mockResult = FLAG('testFlag', 'Cat', false);
      vi.spyOn(featureFlagService, 'resetFeatureFlag').mockResolvedValue(mockResult);

      await featureFlagStore.reset('testFlag' as any);

      expect(featureFlagStore.flags).toHaveProperty('testFlag');
      expect(featureFlagStore.flags.testFlag).toEqual(mockResult);
    });

    it('throws when resetFeatureFlag rejects', async () => {
      vi.spyOn(featureFlagService, 'resetFeatureFlag').mockRejectedValue(new Error('API down'));

      await expect(featureFlagStore.reset('testFlag' as any)).rejects.toThrow('API down');
    });
  });

  describe('byKey', () => {
    it('returns the snapshot for an existing key', () => {
      const snap = FLAG('myFlag', 'Cat', true);
      featureFlagStore.flags = { myFlag: snap };

      expect(featureFlagStore.byKey('myFlag' as any)).toEqual(snap);
    });

    it('returns undefined for a missing key', () => {
      featureFlagStore.flags = {};
      expect(featureFlagStore.byKey('missing' as any)).toBeUndefined();
    });
  });
});
