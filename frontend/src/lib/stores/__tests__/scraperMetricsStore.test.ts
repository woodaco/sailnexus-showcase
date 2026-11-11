vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    getAuthHeaders: vi.fn(() => ({ Authorization: 'Bearer test-token' })),
  },
  extractResponseData: <T,>(response: { success: boolean; data?: unknown }): T | null => {
    if (!response.success || !response.data) return null;
    return response.data as T;
  },
}));

describe('scraperMetricsStore', () => {
  let store: typeof import('../scraperMetricsStore.svelte')['scraperMetricsStore'];
  let apiService: typeof import('$lib/services/apiService')['apiService'];

  beforeEach(async () => {
    const mod = await import('../scraperMetricsStore.svelte');
    const apiMod = await import('$lib/services/apiService');
    store = mod.scraperMetricsStore;
    apiService = apiMod.apiService;
    store.reset();
  });

  describe('initial state', () => {
    it('starts with no statistics or error', () => {
      expect(store.statistics).toBeNull();
      expect(store.error).toBeNull();
    });
  });

  describe('loadScraperStatistics', () => {
    it('writes the response data into store.statistics on success', async () => {
      const stats = { totalRuns: 5, totalItemsAdded: 100 };
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: stats });

      const result = await store.loadScraperStatistics(7);

      expect(apiService.get).toHaveBeenCalledWith(
        '/api/scrapers/7/statistics?days=30',
        { headers: { Authorization: 'Bearer test-token' } },
      );
      expect(result).toEqual(stats);
      expect(store.statistics).toEqual(stats);
    });

    it('honours a custom days argument in the query string', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: {} });
      await store.loadScraperStatistics(7, 90);
      expect(apiService.get).toHaveBeenCalledWith(
        '/api/scrapers/7/statistics?days=90',
        expect.anything(),
      );
    });

    it('returns null and leaves statistics unchanged on success: false', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'denied' });
      const result = await store.loadScraperStatistics(7);
      expect(result).toBeNull();
      expect(store.statistics).toBeNull();
    });

    it('returns null when the apiService throws (network error)', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('offline'));
      const result = await store.loadScraperStatistics(7);
      expect(result).toBeNull();
    });
  });

  describe('getPerformanceMetrics (per-scraper)', () => {
    it('returns the data on success without setting error', async () => {
      const metrics = { successRate: 0.98 };
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: metrics });

      const result = await store.getPerformanceMetrics(3, 14);

      expect(apiService.get).toHaveBeenCalledWith(
        '/api/scrapers/3/metrics?days=14',
        { headers: { Authorization: 'Bearer test-token' } },
      );
      expect(result).toEqual(metrics);
      expect(store.error).toBeNull();
    });

    it('sets error and returns null on success: false', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'forbidden' });
      const result = await store.getPerformanceMetrics(3);
      expect(result).toBeNull();
      expect(store.error).toBe('forbidden');
    });

    it('sets a generic network-error message and returns null on throw', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('offline'));
      const result = await store.getPerformanceMetrics(3);
      expect(result).toBeNull();
      expect(store.error).toBe('Network error occurred');
    });
  });

  describe('getPerformanceTrends', () => {
    it('POSTs the scraperIds + days payload', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: { scraperTrends: [], aggregateTrends: {} } });

      await store.getPerformanceTrends([1, 2, 3], 7);

      expect(apiService.post).toHaveBeenCalledWith(
        '/api/scrapers/performance/trends',
        { scraperIds: [1, 2, 3], days: 7 },
        { headers: { Authorization: 'Bearer test-token' } },
      );
    });

    it('returns the response.data on success', async () => {
      const trends = { scraperTrends: [{ scraperId: 1, scraperName: 'a', dataPoints: [] }], aggregateTrends: {} };
      vi.mocked(apiService.post).mockResolvedValue({ success: true, data: trends });
      await expect(store.getPerformanceTrends([1])).resolves.toEqual(trends);
    });

    it('writes the error and returns null on success: false', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'invalid range' });
      const result = await store.getPerformanceTrends([1]);
      expect(result).toBeNull();
      expect(store.error).toBe('invalid range');
    });

    it('handles a thrown rejection with a generic message', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('disconnected'));
      const result = await store.getPerformanceTrends([1]);
      expect(result).toBeNull();
      expect(store.error).toBe('Network error occurred');
    });
  });

  describe('getScraperHealth', () => {
    it('returns the health response on success', async () => {
      const health = { scraperId: 1, scraperName: 'X', status: 'healthy', consecutiveFailures: 0, errorRate: 0, issues: [], recommendations: [] };
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: health });

      const result = await store.getScraperHealth(1);

      expect(apiService.get).toHaveBeenCalledWith(
        '/api/scrapers/1/health',
        { headers: { Authorization: 'Bearer test-token' } },
      );
      expect(result).toEqual(health);
    });

    it('writes the error and returns null on success: false', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'gone' });
      const result = await store.getScraperHealth(1);
      expect(result).toBeNull();
      expect(store.error).toBe('gone');
    });
  });

  describe('exportPerformanceToPdf', () => {
    let createObjectURL: ReturnType<typeof vi.fn>;
    let revokeObjectURL: ReturnType<typeof vi.fn>;
    let appendChildSpy: ReturnType<typeof vi.spyOn>;
    let removeChildSpy: ReturnType<typeof vi.spyOn>;

    beforeEach(() => {
      createObjectURL = vi.fn(() => 'blob:fake-url');
      revokeObjectURL = vi.fn();
      Object.defineProperty(window.URL, 'createObjectURL', {
        configurable: true,
        value: createObjectURL,
      });
      Object.defineProperty(window.URL, 'revokeObjectURL', {
        configurable: true,
        value: revokeObjectURL,
      });
      appendChildSpy = vi.spyOn(document.body, 'appendChild');
      removeChildSpy = vi.spyOn(document.body, 'removeChild');
    });

    afterEach(() => {
      appendChildSpy.mockRestore();
      removeChildSpy.mockRestore();
    });

    it('triggers a download via a temporary anchor and revokes the object URL', async () => {
      const blob = new Blob(['pdf-bytes'], { type: 'application/pdf' });
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: blob });

      await store.exportPerformanceToPdf();

      expect(createObjectURL).toHaveBeenCalledWith(blob);
      expect(appendChildSpy).toHaveBeenCalled();
      expect(removeChildSpy).toHaveBeenCalled();
      expect(revokeObjectURL).toHaveBeenCalledWith('blob:fake-url');
      expect(store.error).toBeNull();
    });

    it('wraps non-Blob data in a Blob before download', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: { foo: 'bar' } });

      await store.exportPerformanceToPdf();

      expect(createObjectURL).toHaveBeenCalled();
      const blobArg = createObjectURL.mock.calls[0][0] as Blob;
      expect(blobArg).toBeInstanceOf(Blob);
      expect(blobArg.type).toBe('application/pdf');
    });

    it('writes the error and skips download on success: false', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'export failed' });

      await store.exportPerformanceToPdf();

      expect(createObjectURL).not.toHaveBeenCalled();
      expect(store.error).toBe('export failed');
    });

    it('writes a generic network-error message on rejection', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('offline'));
      await store.exportPerformanceToPdf();
      expect(store.error).toBe('Network error occurred');
    });
  });

  describe('clearError + reset', () => {
    it('clearError nulls the error', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'oops' });
      await store.getPerformanceMetrics(1);
      expect(store.error).toBe('oops');
      store.clearError();
      expect(store.error).toBeNull();
    });

    it('reset clears both statistics and error', async () => {
      vi.mocked(apiService.get).mockResolvedValueOnce({ success: true, data: { totalRuns: 1 } });
      await store.loadScraperStatistics(1);
      vi.mocked(apiService.get).mockResolvedValueOnce({ success: false, error: 'x' });
      await store.getPerformanceMetrics(1);
      expect(store.statistics).not.toBeNull();
      expect(store.error).not.toBeNull();

      store.reset();
      expect(store.statistics).toBeNull();
      expect(store.error).toBeNull();
    });
  });
});
