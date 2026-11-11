import { recordListPath, getLastListPath } from '../lastListPath';

describe('lastListPath', () => {
  beforeEach(() => {
    sessionStorage.clear();
  });

  describe('recordListPath', () => {
    it('writes the path into sessionStorage', () => {
      recordListPath('/app/boats?sort=newest');
      expect(sessionStorage.getItem('lastListPath')).toBe('/app/boats?sort=newest');
    });

    it('overwrites a previously recorded path', () => {
      recordListPath('/app/deals');
      recordListPath('/app/favorites');
      expect(sessionStorage.getItem('lastListPath')).toBe('/app/favorites');
    });

    it('ignores empty strings', () => {
      recordListPath('/app/boats');
      recordListPath('');
      expect(sessionStorage.getItem('lastListPath')).toBe('/app/boats');
    });

    it('ignores non-string inputs', () => {
      recordListPath('/app/boats');
      recordListPath(123 as unknown as string);
      expect(sessionStorage.getItem('lastListPath')).toBe('/app/boats');
    });

    it('swallows storage failures (e.g. quota exceeded) without throwing', () => {
      const original = sessionStorage.setItem.bind(sessionStorage);
      const setItemSpy = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
        throw new Error('QuotaExceeded');
      });
      expect(() => recordListPath('/app/boats')).not.toThrow();
      setItemSpy.mockRestore();
      // Sanity check storage still works after restore
      original('lastListPath', '/sanity');
      expect(sessionStorage.getItem('lastListPath')).toBe('/sanity');
    });
  });

  describe('getLastListPath', () => {
    it('returns the recorded path when one exists', () => {
      sessionStorage.setItem('lastListPath', '/app/boats?page=3');
      expect(getLastListPath('/fallback')).toBe('/app/boats?page=3');
    });

    it('returns the fallback when no path is recorded', () => {
      expect(getLastListPath('/app/boats')).toBe('/app/boats');
    });

    it('returns the fallback when the recorded value is empty', () => {
      sessionStorage.setItem('lastListPath', '');
      expect(getLastListPath('/fallback')).toBe('/fallback');
    });

    it('returns the fallback when storage access throws', () => {
      const getItemSpy = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
        throw new Error('SecurityError');
      });
      expect(getLastListPath('/safe')).toBe('/safe');
      getItemSpy.mockRestore();
    });
  });

  describe('round trip', () => {
    it('record → get returns the recorded path', () => {
      recordListPath('/app/boats?q=catalina');
      expect(getLastListPath('/fallback')).toBe('/app/boats?q=catalina');
    });
  });
});
