import { vi, describe, it, expect, beforeEach } from 'vitest';

// Mock apiService - must be before importing the store
vi.mock('$lib/services/apiService', () => {
  const mockApiService = {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
    getAuthHeaders: vi.fn().mockReturnValue({ Authorization: 'Bearer test-token' })
  };
  return {
    apiService: mockApiService,
    extractResponseData: vi.fn((response: { success: boolean; data?: unknown }) => {
      if (!response.success || !response.data) return null;
      return response.data;
    })
  };
});

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    scraperConnection: {
      on: vi.fn(),
      off: vi.fn()
    },
    on: vi.fn(),
    off: vi.fn(),
    start: vi.fn().mockResolvedValue(undefined)
  }
}));

// Import after mocks are set up
import { scraperStore } from '../scraperStore.svelte';
import { apiService } from '$lib/services/apiService';
import { signalrService } from '$lib/services/signalrService.svelte';
import type { ScraperConfiguration, ScraperRun, ScraperTestResult, ScraperRunOptions } from '$lib/types/scraper';
import type {
  ScraperStatisticsExtended,
  ScraperRunResult,
  ValidateConfigurationRequest,
  ValidateConfigurationResponse,
  PerformanceTrendsResponse,
  ScraperHealthResponse,
  BulkOperationResult,
  DetailedScraperProgress
} from '../scraperStore.svelte';

const mockedApi = vi.mocked(apiService);

// Helper to create a mock ScraperConfiguration
function mockScraper(overrides: Partial<ScraperConfiguration> = {}): ScraperConfiguration {
  return {
    id: 1,
    name: 'Test Scraper',
    description: 'A test scraper',
    targetUrl: 'https://example.com',
    isActive: true,
    intervalMinutes: 60,
    status: 'Idle',
    successfulRuns: 5,
    failedRuns: 1,
    totalItemsScraped: 100,
    intelligentScrapingEnabled: false,
    dataType: 'BoatListings',
    autoCreateBoatModels: false,
    createdAt: '2025-01-01T00:00:00Z',
    updatedAt: '2025-01-01T00:00:00Z',
    createdBy: 'admin',
    boatSpecsEnabled: false,
    browserConfig: null,
    config: null,
    discoveryConfig: null,
    domainConfig: null,
    extractionConfig: null,
    ...overrides
  } as ScraperConfiguration;
}

// Helper to reset scraper store state between tests
async function resetStoreState(): Promise<void> {
  // Load empty scrapers to reset
  mockedApi.getPaged.mockResolvedValueOnce({ items: [] });
  await scraperStore.loadScrapers();
  scraperStore.clearError();
  scraperStore.clearCurrentScraper();
  scraperStore.clearAllProgress();
  vi.clearAllMocks();
  // Restore default for getAuthHeaders
  mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
}

describe('scraperStore', () => {
  beforeEach(async () => {
    await resetStoreState();
  });

  // Initial State
  describe('initial state', () => {
    it('has empty scrapers array', () => {
      expect(scraperStore.scrapers).toEqual([]);
    });

    it('has null currentScraper', () => {
      expect(scraperStore.currentScraper).toBeNull();
    });

    it('has null statistics', () => {
      expect(scraperStore.statistics).toBeNull();
    });

    it('has loading set to false', () => {
      expect(scraperStore.loading).toBe(false);
    });

    it('has null error', () => {
      expect(scraperStore.error).toBeNull();
    });

    it('has empty activeProgress map', () => {
      expect(scraperStore.activeProgress.size).toBe(0);
    });

    it('has empty detailedProgress map', () => {
      expect(scraperStore.detailedProgress.size).toBe(0);
    });

    it('has empty progressHistory array', () => {
      expect(scraperStore.progressHistory).toEqual([]);
    });

    it('has activeScrapers as empty array', () => {
      expect(scraperStore.activeScrapers).toEqual([]);
    });

    it('has activeDetailedScrapers as empty array', () => {
      expect(scraperStore.activeDetailedScrapers).toEqual([]);
    });
  });

  // loadScrapers
  describe('loadScrapers()', () => {
    it('sets loading to true during load', async () => {
      let capturedLoading = false;
      mockedApi.getPaged.mockImplementation(async () => {
        capturedLoading = scraperStore.loading;
        return { items: [] };
      });
      await scraperStore.loadScrapers();
      expect(capturedLoading).toBe(true);
    });

    it('populates scrapers on success', async () => {
      const scrapers = [mockScraper({ id: 1 }), mockScraper({ id: 2, name: 'Scraper 2' })];
      mockedApi.getPaged.mockResolvedValueOnce({ items: scrapers });

      await scraperStore.loadScrapers();

      expect(scraperStore.scrapers).toHaveLength(2);
      expect(scraperStore.scrapers[0].id).toBe(1);
      expect(scraperStore.scrapers[1].id).toBe(2);
    });

    it('sets loading to false after success', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({ items: [] });
      await scraperStore.loadScrapers();
      expect(scraperStore.loading).toBe(false);
    });

    it('sets error on network failure', async () => {
      mockedApi.getPaged.mockRejectedValueOnce(new Error('Network error'));
      await scraperStore.loadScrapers();
      expect(scraperStore.error).toBe('Network error occurred');
      expect(scraperStore.loading).toBe(false);
    });

    it('handles missing items in paged response gracefully', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({ totalCount: 0 });
      await scraperStore.loadScrapers();
      expect(scraperStore.scrapers).toEqual([]);
    });

    it('calls correct API endpoint', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({ items: [] });
      await scraperStore.loadScrapers();
      expect(mockedApi.getPaged).toHaveBeenCalledWith(
        '/api/scrapers',
        undefined,
        expect.objectContaining({ signal: expect.any(Object) })
      );
    });

    it('sends no pagination params — the scrapers endpoint returns the full collection', async () => {
      const scrapers = [mockScraper({ id: 1 })];
      mockedApi.getPaged.mockResolvedValueOnce({ items: scrapers });
      await scraperStore.loadScrapers();
      // loadScrapers loads every configured scraper; it must NOT send page/pageSize
      // query params. Asserting the second arg is exactly undefined (not just
      // objectContaining) keeps a future "let's add paging" change from sneaking
      // in here unnoticed.
      expect(mockedApi.getPaged).toHaveBeenCalledTimes(1);
      expect(mockedApi.getPaged).toHaveBeenCalledWith('/api/scrapers', undefined, expect.anything());
      expect(scraperStore.scrapers).toEqual(scrapers);
    });
  });

  // loadScrapers pagination
  describe('loadScrapers() pagination', () => {
    it('forwards {page,pageSize} to apiService.getPaged', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1 })],
        totalCount: 120,
        page: 2,
        pageSize: 10,
        totalPages: 12
      });

      await scraperStore.loadScrapers({ page: 2, pageSize: 10 });

      expect(mockedApi.getPaged).toHaveBeenCalledTimes(1);
      expect(mockedApi.getPaged).toHaveBeenCalledWith(
        '/api/scrapers',
        { page: 2, pageSize: 10 },
        expect.objectContaining({ signal: expect.any(Object) })
      );
    });

    it('sends undefined params when no pagination requested', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({ items: [] });

      await scraperStore.loadScrapers();

      expect(mockedApi.getPaged).toHaveBeenCalledTimes(1);
      expect(mockedApi.getPaged).toHaveBeenCalledWith(
        '/api/scrapers',
        undefined,
        expect.objectContaining({ signal: expect.any(Object) })
      );
    });

    it('exposes totalCount/page/totalPages from the paged result, not scrapers.length', async () => {
      // Two items on this page but 120 total across 12 pages: the store must
      // surface the server's pagination metadata, not default to items.length.
      const pageItems = [mockScraper({ id: 1 }), mockScraper({ id: 2 })];
      mockedApi.getPaged.mockResolvedValueOnce({
        items: pageItems,
        totalCount: 120,
        page: 2,
        pageSize: 10,
        totalPages: 12
      });

      await scraperStore.loadScrapers({ page: 2, pageSize: 10 });

      expect(scraperStore.scrapers).toHaveLength(2);
      expect(scraperStore.totalCount).toBe(120);
      expect(scraperStore.page).toBe(2);
      expect(scraperStore.totalPages).toBe(12);
      expect(scraperStore.pageSize).toBe(10);
      // The whole point: totalCount must NOT be derived from scrapers.length.
      expect(scraperStore.totalCount).not.toBe(scraperStore.scrapers.length);
    });

    it('falls back to defaults when the paged response omits pagination fields', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1 })]
      });

      await scraperStore.loadScrapers();

      expect(scraperStore.totalCount).toBe(0);
      expect(scraperStore.page).toBe(1);
      expect(scraperStore.totalPages).toBe(1);
      expect(scraperStore.pageSize).toBe(50);
    });
  });

  // loadScraper (single)
  describe('loadScraper()', () => {
    it('sets currentScraper on success', async () => {
      const scraper = mockScraper({ id: 5, name: 'Single Scraper' });
      mockedApi.get.mockResolvedValueOnce({ success: true, data: scraper });

      await scraperStore.loadScraper(5);

      expect(scraperStore.currentScraper).not.toBeNull();
      expect(scraperStore.currentScraper!.id).toBe(5);
      expect(scraperStore.currentScraper!.name).toBe('Single Scraper');
    });

    it('sets loading to false after completion', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper() });
      await scraperStore.loadScraper(1);
      expect(scraperStore.loading).toBe(false);
    });

    it('sets error when response has no data', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: null, error: 'Not found' });
      await scraperStore.loadScraper(999);
      expect(scraperStore.error).toBe('Not found');
    });

    it('sets error on network failure', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('timeout'));
      await scraperStore.loadScraper(1);
      expect(scraperStore.error).toBe('Network error occurred');
      expect(scraperStore.loading).toBe(false);
    });

    it('calls correct API endpoint with id', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper() });
      await scraperStore.loadScraper(42);
      expect(mockedApi.get).toHaveBeenCalledWith('/api/scrapers/42', expect.any(Object));
    });
  });

  // createScraper
  describe('createScraper()', () => {
    const createData = {
      name: 'New Scraper',
      description: 'Desc',
      targetUrl: 'https://boats.com'
    };

    it('returns true and adds scraper to list on success', async () => {
      const newScraper = mockScraper({ id: 10, name: 'New Scraper' });
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: newScraper
      });

      const result = await scraperStore.createScraper(createData);

      expect(result).toBe(true);
      expect(scraperStore.scrapers).toHaveLength(1);
      expect(scraperStore.scrapers[0].id).toBe(10);
    });

    it('returns false and sets error on API failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Validation error'
      });

      const result = await scraperStore.createScraper(createData);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Validation error');
    });

    it('returns false and sets error on network failure', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('Connection refused'));

      const result = await scraperStore.createScraper(createData);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });

    it('sets loading to false after completion', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: mockScraper()
      });
      await scraperStore.createScraper(createData);
      expect(scraperStore.loading).toBe(false);
    });

    it('handles direct data response (no nested Success/Data)', async () => {
      const newScraper = mockScraper({ id: 20 });
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: newScraper
      });

      const result = await scraperStore.createScraper(createData);

      expect(result).toBe(true);
      expect(scraperStore.scrapers).toHaveLength(1);
    });
  });

  // updateScraper
  describe('updateScraper()', () => {
    const updateData = {
      id: 1,
      name: 'Updated Scraper',
      description: 'Updated desc',
      targetUrl: 'https://updated.com'
    };

    beforeEach(async () => {
      // Prepopulate store with a scraper
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, name: 'Original' })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns true and updates scraper in list on success', async () => {
      const updated = mockScraper({ id: 1, name: 'Updated Scraper' });
      mockedApi.put.mockResolvedValueOnce({
        success: true,
        data: updated
      });

      const result = await scraperStore.updateScraper(1, updateData);

      expect(result).toBe(true);
      expect(scraperStore.scrapers[0].name).toBe('Updated Scraper');
    });

    it('updates currentScraper if it matches the id', async () => {
      // Set currentScraper
      const original = mockScraper({ id: 1, name: 'Original' });
      mockedApi.get.mockResolvedValueOnce({ success: true, data: original });
      await scraperStore.loadScraper(1);
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });

      const updated = mockScraper({ id: 1, name: 'Updated Scraper' });
      mockedApi.put.mockResolvedValueOnce({
        success: true,
        data: updated
      });

      await scraperStore.updateScraper(1, updateData);

      expect(scraperStore.currentScraper?.name).toBe('Updated Scraper');
    });

    it('returns false and sets error on failure', async () => {
      mockedApi.put.mockResolvedValueOnce({
        success: false,
        error: 'Update failed'
      });

      const result = await scraperStore.updateScraper(1, updateData);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Update failed');
    });

    it('returns false on network error', async () => {
      mockedApi.put.mockRejectedValueOnce(new Error('network'));

      const result = await scraperStore.updateScraper(1, updateData);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // deleteScraper
  describe('deleteScraper()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1 }), mockScraper({ id: 2 })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns true and removes scraper from list on success', async () => {
      mockedApi.delete.mockResolvedValueOnce({ success: true });

      const result = await scraperStore.deleteScraper(1);

      expect(result).toBe(true);
      expect(scraperStore.scrapers).toHaveLength(1);
      expect(scraperStore.scrapers[0].id).toBe(2);
    });

    it('clears currentScraper if deleted scraper was current', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper({ id: 1 }) });
      await scraperStore.loadScraper(1);
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });

      mockedApi.delete.mockResolvedValueOnce({ success: true });

      await scraperStore.deleteScraper(1);

      expect(scraperStore.currentScraper).toBeNull();
    });

    it('returns false and sets error on failure', async () => {
      mockedApi.delete.mockResolvedValueOnce({
        success: false,
        error: 'Cannot delete'
      });

      const result = await scraperStore.deleteScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Cannot delete');
    });

    it('returns false on network error', async () => {
      mockedApi.delete.mockRejectedValueOnce(new Error('net err'));

      const result = await scraperStore.deleteScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // testScraper
  describe('testScraper()', () => {
    it('returns test result on success', async () => {
      const testResult: ScraperTestResult = {
        success: true,
        message: 'OK',
        responseTime: 150,
        detectedAntiBot: false,
        cloudflareDetected: false
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: testResult });

      const result = await scraperStore.testScraper(1);

      expect(result).not.toBeNull();
    });

    it('sends testUrl in body when provided', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true, data: {} });

      await scraperStore.testScraper(1, 'https://test.com');

      expect(mockedApi.post).toHaveBeenCalledWith(
        '/api/scrapers/1/test',
        { testUrl: 'https://test.com' },
        expect.any(Object)
      );
    });

    it('sends empty body when no testUrl', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true, data: {} });

      await scraperStore.testScraper(1);

      expect(mockedApi.post).toHaveBeenCalledWith(
        '/api/scrapers/1/test',
        {},
        expect.any(Object)
      );
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Test failed'
      });

      const result = await scraperStore.testScraper(1);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Test failed');
    });

    it('returns null on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('timeout'));

      const result = await scraperStore.testScraper(1);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // runScraper
  describe('runScraper()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, status: 'Idle' })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns run result on success', async () => {
      const runResult: ScraperRunResult = {
        scraperConfigurationId: 1,
        scraperName: 'Test Scraper',
        success: true,
        itemsAdded: 10,
        itemsUpdated: 0,
        itemsErrored: 0,
        duration: 'PT1S',
        errors: []
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: runResult });

      const result = await scraperStore.runScraper(1);

      expect(result).not.toBeNull();
      expect(result!.success).toBe(true);
      expect(result!.itemsAdded).toBe(10);
    });

    it('updates scraper status to Running then back to Idle on success', async () => {
      const runResult: ScraperRunResult = {
        scraperConfigurationId: 1,
        scraperName: 'Test Scraper',
        success: true,
        itemsAdded: 5,
        itemsUpdated: 0,
        itemsErrored: 0,
        duration: 'PT1S',
        errors: []
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: runResult });

      await scraperStore.runScraper(1);

      // After success, scraper should be Idle
      expect(scraperStore.scrapers[0].status).toBe('Idle');
    });

    it('updates scraper status to Error on API failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Scraper failed'
      });

      const result = await scraperStore.runScraper(1);

      expect(result).toBeNull();
      expect(scraperStore.scrapers[0].status).toBe('Error');
    });

    it('updates scraper status to Error on network failure', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('connection'));

      await scraperStore.runScraper(1);

      expect(scraperStore.scrapers[0].status).toBe('Error');
      expect(scraperStore.error).toBe('Network error occurred');
    });

    it('passes options when provided', async () => {
      const options: ScraperRunOptions = { testMode: true, maxPages: 5 };
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: { Success: true, ItemsFound: 3 }
      });

      await scraperStore.runScraper(1, options);

      expect(mockedApi.post).toHaveBeenCalledWith(
        '/api/scrapers/1/run',
        { options },
        expect.any(Object)
      );
    });
  });

  // toggleScraper
  describe('toggleScraper()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, isActive: true })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns true and updates isActive on success', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true });

      const result = await scraperStore.toggleScraper(1, false);

      expect(result).toBe(true);
      expect(scraperStore.scrapers[0].isActive).toBe(false);
    });

    it('updates currentScraper isActive if matched', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper({ id: 1, isActive: true }) });
      await scraperStore.loadScraper(1);
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });

      mockedApi.post.mockResolvedValueOnce({ success: true });

      await scraperStore.toggleScraper(1, false);

      expect(scraperStore.currentScraper?.isActive).toBe(false);
    });

    it('returns false and sets error on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Toggle failed'
      });

      const result = await scraperStore.toggleScraper(1, false);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Toggle failed');
    });

    it('returns false on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('err'));

      const result = await scraperStore.toggleScraper(1, false);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // loadScraperRuns
  describe('loadScraperRuns()', () => {
    it('returns runs array on success with paged response', async () => {
      const runs: ScraperRun[] = [
        { id: 1, scraperConfigurationId: 1, scraperName: 'S1', startTime: '2025-01-01', status: 'Completed', itemsFound: 10, itemsProcessed: 8, itemsAdded: 5, itemsUpdated: 3, itemsSkipped: 0, itemsErrored: 0, httpRequests: 20, httpErrors: 0, bytesDownloaded: 0, averageResponseTime: 0, errors: [] },
      ];
      mockedApi.get.mockResolvedValueOnce({
        success: true,
        data: { items: runs, totalCount: 1, page: 1, pageSize: 50 }
      });

      const result = await scraperStore.loadScraperRuns(1);

      expect(result).toHaveLength(1);
      expect(result[0].id).toBe(1);
    });

    it('returns empty array when response items missing', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: { totalCount: 0, page: 1, pageSize: 50 } });

      const result = await scraperStore.loadScraperRuns(1);

      expect(result).toEqual([]);
    });

    it('returns empty array when no data', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: false });

      const result = await scraperStore.loadScraperRuns(1);

      expect(result).toEqual([]);
    });

    it('returns empty array on network error', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('network'));

      const result = await scraperStore.loadScraperRuns(1);

      expect(result).toEqual([]);
    });

    it('calls correct endpoint with page and pageSize', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: { items: [], totalCount: 0, page: 2, pageSize: 25 } });

      await scraperStore.loadScraperRuns(5, 2, 25);

      expect(mockedApi.get).toHaveBeenCalledWith(
        '/api/scrapers/5/runs?page=2&pageSize=25',
        expect.any(Object)
      );
    });
  });

  // loadScraperStatistics
  describe('loadScraperStatistics()', () => {
    it('returns statistics and updates store on success', async () => {
      const stats: ScraperStatisticsExtended = {
        totalRuns: 50,
        successfulRuns: 45,
        failedRuns: 5,
        totalItemsScraped: 1000,
        totalItemsAdded: 800,
        totalItemsUpdated: 200
      };
      mockedApi.get.mockResolvedValueOnce({
        success: true,
        data: stats
      });

      const result = await scraperStore.loadScraperStatistics(1);

      expect(result).not.toBeNull();
      expect(result!.totalRuns).toBe(50);
      expect(scraperStore.statistics).not.toBeNull();
      expect(scraperStore.statistics!.totalRuns).toBe(50);
    });

    it('returns null when no data', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: false });

      const result = await scraperStore.loadScraperStatistics(1);

      expect(result).toBeNull();
    });

    it('returns null on network error', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('network'));

      const result = await scraperStore.loadScraperStatistics(1);

      expect(result).toBeNull();
    });

    it('calls correct endpoint with days parameter', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: { totalRuns: 0, successfulRuns: 0, failedRuns: 0, totalItemsScraped: 0 } });

      await scraperStore.loadScraperStatistics(3, 7);

      expect(mockedApi.get).toHaveBeenCalledWith(
        '/api/scrapers/3/statistics?days=7',
        expect.any(Object)
      );
    });
  });

  // startScraper
  describe('startScraper()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, status: 'Idle' })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns true on success and updates status', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: {
          scraperConfigurationId: 1,
          scraperName: 'Test Scraper',
          success: true,
          itemsAdded: 5,
          itemsUpdated: 0,
          itemsErrored: 0,
          duration: 'PT1S',
          errors: []
        }
      });

      const result = await scraperStore.startScraper(1);

      expect(result).toBe(true);
      expect(scraperStore.scrapers[0].status).toBe('Idle');
    });

    it('returns false and sets Error status on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Start failed'
      });

      const result = await scraperStore.startScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.scrapers[0].status).toBe('Error');
    });

    it('returns false on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('conn'));

      const result = await scraperStore.startScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // stopScraper
  describe('stopScraper()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, status: 'Running' })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });
    });

    it('returns true and sets status to Idle on success', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true });

      const result = await scraperStore.stopScraper(1);

      expect(result).toBe(true);
      expect(scraperStore.scrapers[0].status).toBe('Idle');
      expect(scraperStore.scrapers[0].isActive).toBe(false);
    });

    it('updates currentScraper if it matches', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper({ id: 1, status: 'Running' }) });
      await scraperStore.loadScraper(1);
      vi.clearAllMocks();
      mockedApi.getAuthHeaders.mockReturnValue({ Authorization: 'Bearer test-token' });

      mockedApi.post.mockResolvedValueOnce({ success: true });

      await scraperStore.stopScraper(1);

      expect(scraperStore.currentScraper?.status).toBe('Idle');
      expect(scraperStore.currentScraper?.isActive).toBe(false);
    });

    it('returns false and sets error on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Stop failed'
      });

      const result = await scraperStore.stopScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Stop failed');
    });

    it('returns false on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('err'));

      const result = await scraperStore.stopScraper(1);

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // getScraperHealth
  describe('getScraperHealth()', () => {
    it('returns health data on success', async () => {
      const health: ScraperHealthResponse = {
        scraperId: 1,
        scraperName: 'Test',
        status: 'healthy',
        consecutiveFailures: 0,
        errorRate: 0,
        issues: [],
        recommendations: []
      };
      mockedApi.get.mockResolvedValueOnce({ success: true, data: health });

      const result = await scraperStore.getScraperHealth(1);

      expect(result).not.toBeNull();
      expect(result!.status).toBe('healthy');
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.get.mockResolvedValueOnce({
        success: false,
        error: 'Health check failed'
      });

      const result = await scraperStore.getScraperHealth(1);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Health check failed');
    });

    it('returns null on network error', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('network'));

      const result = await scraperStore.getScraperHealth(1);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // bulkOperation
  describe('bulkOperation()', () => {
    it('returns result and reloads scrapers on success', async () => {
      const bulkResult: BulkOperationResult = {
        success: true,
        message: 'OK',
        affectedCount: 3,
        failedCount: 0
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: bulkResult });
      // loadScrapers is called internally
      mockedApi.getPaged.mockResolvedValueOnce({ items: [] });

      const result = await scraperStore.bulkOperation([1, 2, 3], 'start');

      expect(result).not.toBeNull();
      expect(result!.affectedCount).toBe(3);
      // Verify loadScrapers was called (the getPaged for /api/scrapers)
      expect(mockedApi.getPaged).toHaveBeenCalled();
    });

    it('capitalizes operation name in request', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true, data: {} });
      mockedApi.getPaged.mockResolvedValueOnce({ items: [] });

      await scraperStore.bulkOperation([1], 'delete');

      expect(mockedApi.post).toHaveBeenCalledWith(
        '/api/scrapers/bulk',
        { scraperConfigurationIds: [1], operation: 'Delete' },
        expect.any(Object)
      );
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'Bulk op failed'
      });

      const result = await scraperStore.bulkOperation([1, 2], 'stop');

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Bulk op failed');
    });

    it('returns null on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('conn'));

      const result = await scraperStore.bulkOperation([1], 'enable');

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // Progress Tracking
  describe('progress tracking', () => {
    it('updateScraperProgress adds progress entry', () => {
      scraperStore.updateScraperProgress('run-1', {
        runId: 'run-1',
        scraperId: '1',
        scraperName: 'Test',
        stage: 'Scraping',
        itemsScraped: 5,
        currentUrl: 'https://example.com/page1',
        progress: 50
      });

      expect(scraperStore.activeProgress.size).toBe(1);
      const progress = scraperStore.activeProgress.get('run-1');
      expect(progress).toBeDefined();
      expect(progress!.stage).toBe('Scraping');
      expect(progress!.itemsScraped).toBe(5);
    });

    it('updateScraperProgress merges with existing entry', () => {
      scraperStore.updateScraperProgress('run-1', {
        runId: 'run-1',
        scraperId: '1',
        scraperName: 'Test',
        stage: 'Starting',
        progress: 0
      });

      scraperStore.updateScraperProgress('run-1', {
        stage: 'Scraping',
        itemsScraped: 10,
        currentUrl: 'https://example.com/page2',
        progress: 75
      });

      const progress = scraperStore.activeProgress.get('run-1');
      expect(progress!.stage).toBe('Scraping');
      expect(progress!.itemsScraped).toBe(10);
      expect(progress!.scraperName).toBe('Test');
    });

    it('updateScraperProgress ignores empty runId', () => {
      scraperStore.updateScraperProgress('', { stage: 'Test' });
      expect(scraperStore.activeProgress.size).toBe(0);
    });

    it('updateScraperProgress tracks history when url and items present', () => {
      scraperStore.updateScraperProgress('run-1', {
        currentUrl: 'https://example.com/page1',
        itemsScraped: 3
      });

      expect(scraperStore.progressHistory).toHaveLength(1);
      expect(scraperStore.progressHistory[0].url).toBe('https://example.com/page1');
    });

    it('clearScraperProgress removes a specific run', () => {
      scraperStore.updateScraperProgress('run-1', { runId: 'run-1', stage: 'A' });
      scraperStore.updateScraperProgress('run-2', { runId: 'run-2', stage: 'B' });

      scraperStore.clearScraperProgress('run-1');

      expect(scraperStore.activeProgress.size).toBe(1);
      expect(scraperStore.activeProgress.has('run-1')).toBe(false);
      expect(scraperStore.activeProgress.has('run-2')).toBe(true);
    });

    it('clearScraperProgress ignores empty runId', () => {
      scraperStore.updateScraperProgress('run-1', { runId: 'run-1' });
      scraperStore.clearScraperProgress('');
      expect(scraperStore.activeProgress.size).toBe(1);
    });

    it('clearAllProgress resets all progress state', () => {
      scraperStore.updateScraperProgress('run-1', { runId: 'run-1', currentUrl: 'x', itemsScraped: 1 });
      scraperStore.updateDetailedProgress({
        runId: 100,
        scraperId: 1,
        scraperName: 'Test',
        timestamp: '2025-01-01',
        phase: 'scraping',
        progressPercentage: 50,
        phaseProgress: 50,
        itemsFound: 5,
        itemsProcessed: 3,
        itemsSuccessful: 3,
        itemsFailed: 0,
        phaseElapsedMs: 1000,
        totalElapsedMs: 2000,
        averageQualityScore: 0.9,
        extractionConfidence: 0.85,
        pagesLoaded: 5,
        bytesDownloaded: 50000,
        requestsMade: 10,
        errorsEncountered: 0,
        status: 'running',
        pythonService: true
      });

      scraperStore.clearAllProgress();

      expect(scraperStore.activeProgress.size).toBe(0);
      expect(scraperStore.detailedProgress.size).toBe(0);
      expect(scraperStore.progressHistory).toEqual([]);
    });

    it('activeScrapers returns array from activeProgress map', () => {
      scraperStore.updateScraperProgress('run-1', { runId: 'run-1', scraperName: 'A' });
      scraperStore.updateScraperProgress('run-2', { runId: 'run-2', scraperName: 'B' });

      expect(scraperStore.activeScrapers).toHaveLength(2);
    });
  });

  // Detailed Progress Tracking
  describe('detailed progress tracking', () => {
    const detailedProgressData: DetailedScraperProgress = {
      runId: 100,
      scraperId: 1,
      scraperName: 'Test Scraper',
      timestamp: '2025-01-01T00:00:00Z',
      phase: 'extraction',
      subPhase: 'parsing',
      phaseDisplayName: 'Extracting Data',
      progressPercentage: 60,
      phaseProgress: 40,
      itemsFound: 20,
      itemsProcessed: 12,
      itemsSuccessful: 11,
      itemsFailed: 1,
      currentUrl: 'https://example.com/boats/1',
      currentAction: 'Parsing boat details',
      phaseElapsedMs: 5000,
      totalElapsedMs: 15000,
      averageQualityScore: 0.92,
      extractionConfidence: 0.88,
      pagesLoaded: 12,
      bytesDownloaded: 120000,
      requestsMade: 24,
      errorsEncountered: 1,
      status: 'running',
      pythonService: true
    };

    it('updateDetailedProgress stores progress by runId', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);

      expect(scraperStore.detailedProgress.size).toBe(1);
      const stored = scraperStore.detailedProgress.get(100);
      expect(stored).toBeDefined();
      expect(stored!.phase).toBe('extraction');
    });

    it('updateDetailedProgress also updates legacy progress', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);

      expect(scraperStore.activeProgress.size).toBe(1);
      const legacy = scraperStore.activeProgress.get('100');
      expect(legacy).toBeDefined();
      expect(legacy!.scraperId).toBe('1');
    });

    it('updateDetailedProgress tracks history', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);

      expect(scraperStore.progressHistory.length).toBeGreaterThan(0);
    });

    it('updateDetailedProgress ignores null/undefined progress', () => {
      scraperStore.updateDetailedProgress(null as unknown as DetailedScraperProgress);
      expect(scraperStore.detailedProgress.size).toBe(0);
    });

    it('updateDetailedProgress ignores progress with no runId', () => {
      scraperStore.updateDetailedProgress({ ...detailedProgressData, runId: 0 });
      // runId 0 is falsy, should be ignored
      expect(scraperStore.detailedProgress.size).toBe(0);
    });

    it('getDetailedProgress retrieves by runId', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);

      const result = scraperStore.getDetailedProgress(100);
      expect(result).toBeDefined();
      expect(result!.scraperName).toBe('Test Scraper');
    });

    it('getDetailedProgress returns undefined for missing runId', () => {
      const result = scraperStore.getDetailedProgress(999);
      expect(result).toBeUndefined();
    });

    it('clearDetailedProgress removes specific run', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);
      scraperStore.updateDetailedProgress({ ...detailedProgressData, runId: 200 });

      scraperStore.clearDetailedProgress(100);

      expect(scraperStore.detailedProgress.size).toBe(1);
      expect(scraperStore.detailedProgress.has(100)).toBe(false);
      expect(scraperStore.detailedProgress.has(200)).toBe(true);
    });

    it('activeDetailedScrapers returns array from detailedProgress map', () => {
      scraperStore.updateDetailedProgress(detailedProgressData);
      scraperStore.updateDetailedProgress({ ...detailedProgressData, runId: 200 });

      expect(scraperStore.activeDetailedScrapers).toHaveLength(2);
    });
  });

  // Dashboard metric helpers
  describe('dashboard metrics', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [
          mockScraper({ id: 1, status: 'Running' }),
          mockScraper({ id: 2, status: 'Idle' }),
          mockScraper({ id: 3, status: 'Error', lastError: 'fail', updatedAt: new Date().toISOString() }),
          mockScraper({ id: 4, status: 'running' })
        ]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
    });

    it('activeScrapersCount counts Running and running status', () => {
      expect(scraperStore.activeScrapersCount).toBe(2);
    });

    it('totalScrapersCount returns total scrapers', () => {
      expect(scraperStore.totalScrapersCount).toBe(4);
    });

    it('recentErrorsCount counts error scrapers', () => {
      expect(scraperStore.recentErrorsCount).toBeGreaterThanOrEqual(1);
    });
  });

  // clearError and clearCurrentScraper
  describe('clearError()', () => {
    it('sets error to null', async () => {
      mockedApi.getPaged.mockRejectedValueOnce(new Error('error'));
      await scraperStore.loadScrapers();
      expect(scraperStore.error).not.toBeNull();

      scraperStore.clearError();
      expect(scraperStore.error).toBeNull();
    });
  });

  describe('clearCurrentScraper()', () => {
    it('sets currentScraper to null', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper({ id: 1 }) });
      await scraperStore.loadScraper(1);
      expect(scraperStore.currentScraper).not.toBeNull();

      scraperStore.clearCurrentScraper();
      expect(scraperStore.currentScraper).toBeNull();
    });
  });

  // updateScraperStatus / updateScraperResults
  describe('updateScraperStatus()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, status: 'Idle' })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
    });

    it('updates scraper status in the list', () => {
      scraperStore.updateScraperStatus('1', 'Running');
      expect(scraperStore.scrapers[0].status).toBe('Running');
    });

    it('updates currentScraper status if matched', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: mockScraper({ id: 1 }) });
      await scraperStore.loadScraper(1);

      scraperStore.updateScraperStatus('1', 'Error');
      expect(scraperStore.currentScraper?.status).toBe('Error');
    });
  });

  describe('updateScraperResults()', () => {
    beforeEach(async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [mockScraper({ id: 1, status: 'Running', totalItemsScraped: 100, successfulRuns: 5, failedRuns: 1 })]
      });
      await scraperStore.loadScrapers();
      vi.clearAllMocks();
    });

    it('updates scraper with success result', () => {
      scraperStore.updateScraperResults('1', {
        scraperConfigurationId: 1,
        scraperName: 'Test',
        success: true,
        itemsAdded: 10,
        itemsUpdated: 5,
        itemsErrored: 0,
        duration: 'PT1S',
        errors: []
      });

      expect(scraperStore.scrapers[0].status).toBe('Idle');
      expect(scraperStore.scrapers[0].totalItemsScraped).toBe(115);
      expect(scraperStore.scrapers[0].successfulRuns).toBe(6);
    });

    it('updates scraper with failure result', () => {
      scraperStore.updateScraperResults('1', {
        scraperConfigurationId: 1,
        scraperName: 'Test',
        success: false,
        itemsAdded: 0,
        itemsUpdated: 0,
        itemsErrored: 1,
        duration: 'PT1S',
        errors: ['err']
      });

      expect(scraperStore.scrapers[0].status).toBe('Error');
      expect(scraperStore.scrapers[0].failedRuns).toBe(2);
    });
  });

  // validateConfiguration
  describe('validateConfiguration()', () => {
    it('returns validation result on success', async () => {
      const validationResult: ValidateConfigurationResponse = {
        isValid: true,
        message: 'Valid',
        warnings: ['Consider adding more selectors']
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: validationResult });

      const request: ValidateConfigurationRequest = { targetUrl: 'https://boats.com' };
      const result = await scraperStore.validateConfiguration(request);

      expect(result).not.toBeNull();
      expect(result!.isValid).toBe(true);
    });

    it('returns null on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: false, error: 'Invalid' });

      const result = await scraperStore.validateConfiguration({ targetUrl: 'https://bad.com' });

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Invalid');
    });
  });

  // getPerformanceTrends
  describe('getPerformanceTrends()', () => {
    it('returns trends data on success', async () => {
      const trends: PerformanceTrendsResponse = {
        scraperTrends: [],
        aggregateTrends: {
          totalItems: 500,
          averageSuccessRate: 0.95,
          totalErrors: 10,
          periodStart: '2025-01-01',
          periodEnd: '2025-01-31'
        }
      };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: trends });

      const result = await scraperStore.getPerformanceTrends([1, 2], 30);

      expect(result).not.toBeNull();
      expect(result!.aggregateTrends.totalItems).toBe(500);
    });

    it('returns null on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: false, error: 'Failed' });

      const result = await scraperStore.getPerformanceTrends([1]);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Failed');
    });
  });

  // getTemplates
  describe('getTemplates()', () => {
    it('returns templates on success with nested response', async () => {
      const templates = [
        { id: 1, name: 'Template 1', description: 'D1', settings: '{}', isBuiltIn: true, createdAt: '', updatedAt: '' }
      ];
      mockedApi.get.mockResolvedValueOnce({
        success: true,
        data: templates
      });

      const result = await scraperStore.getTemplates();

      expect(result).toHaveLength(1);
      expect(result[0].name).toBe('Template 1');
    });

    it('returns empty array on failure', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: false });

      const result = await scraperStore.getTemplates();

      expect(result).toEqual([]);
    });

    it('returns empty array on network error', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('err'));

      const result = await scraperStore.getTemplates();

      expect(result).toEqual([]);
    });
  });

  // exportConfigurations / importConfigurations
  describe('exportConfigurations()', () => {
    it('returns JSON string on success', async () => {
      const exportData = [{ id: 1, name: 'Export' }];
      mockedApi.get.mockResolvedValueOnce({ success: true, data: exportData });

      const result = await scraperStore.exportConfigurations();

      expect(result).not.toBeNull();
      expect(JSON.parse(result!)).toEqual(exportData);
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: false, error: 'Export failed' });

      const result = await scraperStore.exportConfigurations();

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Export failed');
    });
  });

  describe('importConfigurations()', () => {
    it('returns true and reloads scrapers on success', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true });
      // loadScrapers called internally
      mockedApi.getPaged.mockResolvedValueOnce({ items: [mockScraper()] });

      const result = await scraperStore.importConfigurations('[]');

      expect(result).toBe(true);
    });

    it('returns false on invalid JSON', async () => {
      const result = await scraperStore.importConfigurations('not-json{');

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Invalid JSON data or network error');
    });

    it('returns false on API failure', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: false, error: 'Import failed' });

      const result = await scraperStore.importConfigurations('[]');

      expect(result).toBe(false);
      expect(scraperStore.error).toBe('Import failed');
    });
  });

  // initializeSignalR
  describe('initializeSignalR()', () => {
    it('registers ReceiveScraperStatusUpdate handler on scraperConnection', () => {
      scraperStore.initializeSignalR();

      expect(signalrService.scraperConnection!.on).toHaveBeenCalledWith(
        'ReceiveScraperStatusUpdate',
        expect.any(Function)
      );
    });
  });

  // loadActiveRuns
  describe('loadActiveRuns()', () => {
    it('populates active progress from API response', async () => {
      const activeRuns = [
        { runId: 1, scraperId: 10, scraperName: 'Active 1', stage: 'Scraping', itemsScraped: 5, progress: 50 },
        { runId: 2, scraperId: 20, scraperName: 'Active 2', stage: 'Discovery', itemsScraped: 0, progress: 10 }
      ];
      mockedApi.get.mockResolvedValueOnce({ success: true, data: activeRuns });

      await scraperStore.loadActiveRuns();

      expect(scraperStore.activeProgress.size).toBe(2);
    });

    it('does not set error on failure (background operation)', async () => {
      mockedApi.get.mockRejectedValueOnce(new Error('background fail'));

      await scraperStore.loadActiveRuns();

      // Error should NOT be set for background recovery
      expect(scraperStore.error).toBeNull();
    });
  });

  // autoDetectScraper
  describe('autoDetectScraper()', () => {
    it('returns detected scraper and adds to list on success', async () => {
      const detected = mockScraper({ id: 50, name: 'Auto Detected' });
      mockedApi.post.mockResolvedValueOnce({ success: true, data: detected });

      const result = await scraperStore.autoDetectScraper('https://boats.com');

      expect(result).not.toBeNull();
      expect(scraperStore.scrapers).toHaveLength(1);
      expect(scraperStore.scrapers[0].id).toBe(50);
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: false, error: 'Auto detect failed' });

      const result = await scraperStore.autoDetectScraper('https://bad.com');

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Auto detect failed');
    });
  });

  // exploreWebsite
  describe('exploreWebsite()', () => {
    it('returns explore result on success', async () => {
      const exploreResult = { urls: ['https://boats.com/page1'], totalFound: 1 };
      mockedApi.post.mockResolvedValueOnce({ success: true, data: exploreResult });

      const result = await scraperStore.exploreWebsite('https://boats.com', { maxPages: 10 });

      expect(result).not.toBeNull();
    });

    it('returns null on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: false, error: 'Explore failed' });

      const result = await scraperStore.exploreWebsite('https://bad.com');

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Explore failed');
    });

    it('returns null on network error', async () => {
      mockedApi.post.mockRejectedValueOnce(new Error('network'));

      const result = await scraperStore.exploreWebsite('https://example.com');

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Network error occurred');
    });
  });

  // getPerformanceMetrics
  describe('getPerformanceMetrics()', () => {
    it('returns metrics on success', async () => {
      const metrics = { avgResponseTime: 200, successRate: 0.95 };
      mockedApi.get.mockResolvedValueOnce({ success: true, data: metrics });

      const result = await scraperStore.getPerformanceMetrics(1, 7);

      expect(result).not.toBeNull();
    });

    it('returns null and sets error on failure', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: false, error: 'Metrics failed' });

      const result = await scraperStore.getPerformanceMetrics(1);

      expect(result).toBeNull();
      expect(scraperStore.error).toBe('Metrics failed');
    });

    it('calls correct endpoint with days', async () => {
      mockedApi.get.mockResolvedValueOnce({ success: true, data: {} });

      await scraperStore.getPerformanceMetrics(5, 14);

      expect(mockedApi.get).toHaveBeenCalledWith('/api/scrapers/5/metrics?days=14', expect.any(Object));
    });
  });
});
