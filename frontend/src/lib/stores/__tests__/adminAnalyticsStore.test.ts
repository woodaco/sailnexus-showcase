import { adminAnalyticsStore } from '../adminAnalyticsStore.svelte';
import { apiService } from '../../services/apiService';

// Mock apiService
vi.mock('../../services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    getAdminOverview: vi.fn(),
    getAdminScraperAnalytics: vi.fn(),
    getAdminQualityAnalytics: vi.fn(),
    getAdminPerformanceAnalytics: vi.fn(),
  },
}));

// Mock appStore (adminAnalyticsStore does not use notifications, but
// the module graph may pull it in transitively)
vi.mock('../appStore.svelte', () => ({
  notifications: { add: vi.fn() },
}));

// Helpers — fixtures mirror the backend DTOs in DTOs/Analytics/*.cs
// field-for-field; the store assigns them directly with no mapping layer.

function makeOverviewResponse(overrides: Record<string, unknown> = {}) {
  return {
    success: true,
    data: {
      totalScrapers: 8,
      activeScrapers: 5,
      totalRuns: 200,
      successfulRuns: 188,
      successRate: 94,
      totalItemsToday: 350,
      itemsThisWeek: 2100,
      recentErrors: 0,
      totalListings: 5000,
      newListingsToday: 42,
      systemHealth: 'good',
      uptime: 99.9,
      dataQualityScore: 87,
      totalItemsProcessed: 12000,
      avgResponseTimeSeconds: 95,
      runningScrapers: 1,
      itemsYesterday: 280,
      successRateLastWeek: 93,
      alertsLastHour: 0,
      ...overrides,
    },
  } as unknown as Awaited<ReturnType<typeof apiService.getAdminOverview>>;
}

function makeScraperAnalyticsResponse(scrapers: Record<string, unknown>[] = []) {
  const defaultScrapers = scrapers.length
    ? scrapers
    : [
        {
          scraperConfigurationId: 1,
          scraperName: 'YachtWorld',
          status: 'Active',
          responseTime: 120,
          throughput: 35,
          errorRate: 4,
          totalRuns: 50,
          successfulRuns: 48,
          failedRuns: 2,
          totalItemsScraped: 1750,
          lastRun: '2025-01-15T10:00:00Z',
        },
        {
          scraperConfigurationId: 2,
          scraperName: 'BoatTrader',
          status: 'Active',
          responseTime: 90,
          throughput: 20,
          errorRate: 16.7,
          totalRuns: 30,
          successfulRuns: 25,
          failedRuns: 5,
          totalItemsScraped: 600,
          lastRun: '2025-01-15T09:00:00Z',
        },
      ];
  return { success: true, data: defaultScrapers } as unknown as Awaited<
    ReturnType<typeof apiService.getAdminScraperAnalytics>
  >;
}

function makeQualityResponse(overrides: Record<string, unknown> = {}) {
  return {
    success: true,
    data: {
      totalRecords: 1000,
      validRecords: 950,
      incompleteRecords: 50,
      duplicateRecords: 20,
      overallScore: 85,
      dataCompleteness: 92,
      dataAccuracy: 88,
      dataConsistency: 85,
      issues: [
        { type: 'Missing Price', count: 30, severity: 'high', description: 'Listings without price information' },
        { type: 'Duplicate Listings', count: 20, severity: 'medium', description: 'Duplicate listings detected' },
      ],
      ...overrides,
    },
  } as unknown as Awaited<ReturnType<typeof apiService.getAdminQualityAnalytics>>;
}

function makePerformanceResponse(overrides: Record<string, unknown> = {}) {
  return {
    success: true,
    data: {
      period: '7d',
      averageRunSeconds: 250,
      p95RunSeconds: 480,
      p99RunSeconds: 600,
      throughput: 120,
      errorRate: 0.5,
      runsPerDay: 12,
      systemLoad: 45,
      memoryUsage: 62,
      diskUsage: 55,
      uptimeSeconds: 86400,
      scraperPerformance: [],
      ...overrides,
    },
  } as unknown as Awaited<ReturnType<typeof apiService.getAdminPerformanceAnalytics>>;
}

describe('adminAnalyticsStore', () => {
  // Reset store state between tests by reloading with known defaults
  beforeEach(() => {
    // Clear reactive state by setting to nulls
    (adminAnalyticsStore as any).overview = null;
    (adminAnalyticsStore as any).scraperAnalytics = null;
    (adminAnalyticsStore as any).qualityAnalytics = null;
    (adminAnalyticsStore as any).performanceAnalytics = null;
    (adminAnalyticsStore as any).loading = { overview: false, scrapers: false, quality: false, performance: false };
    (adminAnalyticsStore as any).errors = { overview: null, scrapers: null, quality: null, performance: null };
    (adminAnalyticsStore as any).lastUpdated = { overview: null, scrapers: null, quality: null, performance: null };
    adminAnalyticsStore.stopAutoRefresh();
  });

  // Initial state

  describe('initial state', () => {
    it('has overview set to null', () => {
      expect(adminAnalyticsStore.overview).toBeNull();
    });

    it('has scraperAnalytics set to null', () => {
      expect(adminAnalyticsStore.scraperAnalytics).toBeNull();
    });

    it('has qualityAnalytics set to null', () => {
      expect(adminAnalyticsStore.qualityAnalytics).toBeNull();
    });

    it('has performanceAnalytics set to null', () => {
      expect(adminAnalyticsStore.performanceAnalytics).toBeNull();
    });

    it('has all loading states false', () => {
      expect(adminAnalyticsStore.loading.overview).toBe(false);
      expect(adminAnalyticsStore.loading.scrapers).toBe(false);
      expect(adminAnalyticsStore.loading.quality).toBe(false);
      expect(adminAnalyticsStore.loading.performance).toBe(false);
    });

    it('has all errors null', () => {
      expect(adminAnalyticsStore.errors.overview).toBeNull();
      expect(adminAnalyticsStore.errors.scrapers).toBeNull();
      expect(adminAnalyticsStore.errors.quality).toBeNull();
      expect(adminAnalyticsStore.errors.performance).toBeNull();
    });
  });

  // loadOverview

  describe('loadOverview()', () => {
    it('stores the backend overview DTO directly', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());

      await adminAnalyticsStore.loadOverview();

      expect(adminAnalyticsStore.overview).not.toBeNull();
      const ov = adminAnalyticsStore.overview!;
      expect(ov.totalListings).toBe(5000);
      expect(ov.newListingsToday).toBe(42);
      expect(ov.totalScrapers).toBe(8);
      expect(ov.activeScrapers).toBe(5);
      expect(ov.successfulRuns).toBe(188);
      expect(ov.itemsThisWeek).toBe(2100);
      expect(ov.systemHealth).toBe('good');
      expect(ov.uptime).toBe(99.9);
      expect(ov.dataQualityScore).toBe(87);
    });

    it('sets loading to true during fetch and false afterwards', async () => {
      let resolvePromise: (v: any) => void;
      vi.mocked(apiService.getAdminOverview).mockReturnValueOnce(
        new Promise((r) => { resolvePromise = r; })
      );

      const promise = adminAnalyticsStore.loadOverview();
      expect(adminAnalyticsStore.loading.overview).toBe(true);

      resolvePromise!(makeOverviewResponse());
      await promise;
      expect(adminAnalyticsStore.loading.overview).toBe(false);
    });

    it('sets lastUpdated.overview on success', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());

      await adminAnalyticsStore.loadOverview();

      expect(adminAnalyticsStore.lastUpdated.overview).toBeInstanceOf(Date);
    });

    it('records error when API returns unsuccessful response', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce({
        success: false,
        error: 'Unauthorized',
        data: null as any,
      });

      await adminAnalyticsStore.loadOverview();

      expect(adminAnalyticsStore.errors.overview).toBe('Unauthorized');
      expect(adminAnalyticsStore.overview).toBeNull();
    });

    it('records error on exception', async () => {
      vi.mocked(apiService.getAdminOverview).mockRejectedValueOnce(new Error('Connection refused'));

      await adminAnalyticsStore.loadOverview();

      expect(adminAnalyticsStore.errors.overview).toBe('Connection refused');
    });

    it('exposes the recent-errors count via recentErrorsCount getter', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(
        makeOverviewResponse({ recentErrors: 2 })
      );

      await adminAnalyticsStore.loadOverview();

      expect(adminAnalyticsStore.recentErrorsCount).toBe(2);
    });
  });

  // loadScraperAnalytics

  describe('loadScraperAnalytics()', () => {
    it('aggregates per-scraper data into combined ScraperAnalytics', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse()
      );

      await adminAnalyticsStore.loadScraperAnalytics();

      expect(adminAnalyticsStore.scraperAnalytics).not.toBeNull();
      expect(adminAnalyticsStore.scraperAnalytics!.totalRuns).toBe(80); // 50 + 30
      expect(adminAnalyticsStore.scraperAnalytics!.successfulRuns).toBe(73); // 48 + 25
      expect(adminAnalyticsStore.scraperAnalytics!.failedRuns).toBe(7); // 2 + 5
      expect(adminAnalyticsStore.scraperAnalytics!.scraperPerformance).toHaveLength(2);
    });

    it('computes average run time across scrapers', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse()
      );

      await adminAnalyticsStore.loadScraperAnalytics();

      // (120 + 90) / 2 = 105 seconds
      expect(adminAnalyticsStore.scraperAnalytics!.averageRunTime).toBe(105);
    });

    it('maps individual scraper performance entries', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse()
      );

      await adminAnalyticsStore.loadScraperAnalytics();

      const first = adminAnalyticsStore.scraperAnalytics!.scraperPerformance[0];
      expect(first.scraperId).toBe(1);
      expect(first.name).toBe('YachtWorld');
      expect(first.successRate).toBe(96); // 48 / 50
      expect(first.avgListingsPerRun).toBe(35);
      expect(first.lastRun).toBe('2025-01-15T10:00:00Z');
      expect(first.status).toBe('Active');
    });

    it('sets loading and clears it', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse()
      );

      await adminAnalyticsStore.loadScraperAnalytics();

      expect(adminAnalyticsStore.loading.scrapers).toBe(false);
    });

    it('records error on failed response', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce({
        success: false,
        error: 'Forbidden',
        data: null as any,
      });

      await adminAnalyticsStore.loadScraperAnalytics();

      expect(adminAnalyticsStore.errors.scrapers).toBe('Forbidden');
    });

    it('records error on exception', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockRejectedValueOnce(new Error('Timeout'));

      await adminAnalyticsStore.loadScraperAnalytics();

      expect(adminAnalyticsStore.errors.scrapers).toBe('Timeout');
    });
  });

  // loadQualityAnalytics

  describe('loadQualityAnalytics()', () => {
    it('stores the backend quality DTO directly', async () => {
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(makeQualityResponse());

      await adminAnalyticsStore.loadQualityAnalytics();

      expect(adminAnalyticsStore.qualityAnalytics).not.toBeNull();
      const qa = adminAnalyticsStore.qualityAnalytics!;
      expect(qa.overallScore).toBe(85);
      expect(qa.dataCompleteness).toBe(92);
      expect(qa.dataAccuracy).toBe(88);
      expect(qa.dataConsistency).toBe(85);
      expect(qa.totalRecords).toBe(1000);
      expect(qa.validRecords).toBe(950);
      expect(qa.incompleteRecords).toBe(50);
      expect(qa.duplicateRecords).toBe(20);
    });

    it('carries the per-category issue list through', async () => {
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(makeQualityResponse());

      await adminAnalyticsStore.loadQualityAnalytics();

      expect(adminAnalyticsStore.qualityAnalytics!.issues).toHaveLength(2);
      expect(adminAnalyticsStore.qualityAnalytics!.issues[0].type).toBe('Missing Price');
    });

    it('records error on failed response', async () => {
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce({
        success: false,
        error: 'No data',
        data: null as any,
      });

      await adminAnalyticsStore.loadQualityAnalytics();

      expect(adminAnalyticsStore.errors.quality).toBe('No data');
    });
  });

  // loadPerformanceAnalytics

  describe('loadPerformanceAnalytics()', () => {
    it('stores the backend performance DTO directly', async () => {
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(
        makePerformanceResponse()
      );

      await adminAnalyticsStore.loadPerformanceAnalytics();

      expect(adminAnalyticsStore.performanceAnalytics).not.toBeNull();
      const pa = adminAnalyticsStore.performanceAnalytics!;
      expect(pa.period).toBe('7d');
      expect(pa.averageRunSeconds).toBe(250);
      expect(pa.p95RunSeconds).toBe(480);
      expect(pa.systemLoad).toBe(45);
      expect(pa.memoryUsage).toBe(62);
      expect(pa.diskUsage).toBe(55);
      expect(pa.errorRate).toBe(0.5);
      expect(pa.runsPerDay).toBe(12);
      expect(pa.uptimeSeconds).toBe(86400);
    });

    it('records error on exception', async () => {
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockRejectedValueOnce(
        new Error('DB down')
      );

      await adminAnalyticsStore.loadPerformanceAnalytics();

      expect(adminAnalyticsStore.errors.performance).toBe('DB down');
    });
  });

  // Computed properties

  describe('computed properties', () => {
    it('isLoading returns true if any section is loading', () => {
      (adminAnalyticsStore as any).loading = { overview: false, scrapers: true, quality: false, performance: false };
      expect(adminAnalyticsStore.isLoading).toBe(true);
    });

    it('isLoading returns false if no sections are loading', () => {
      expect(adminAnalyticsStore.isLoading).toBe(false);
    });

    it('hasErrors returns true if any section has an error', () => {
      (adminAnalyticsStore as any).errors = { overview: 'error', scrapers: null, quality: null, performance: null };
      expect(adminAnalyticsStore.hasErrors).toBe(true);
    });

    it('hasErrors returns false if no errors', () => {
      expect(adminAnalyticsStore.hasErrors).toBe(false);
    });

    it('systemHealthStatus returns unknown without overview', () => {
      expect(adminAnalyticsStore.systemHealthStatus).toBe('unknown');
    });

    it('systemHealthStatus maps backend "good" to healthy', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());
      await adminAnalyticsStore.loadOverview();
      expect(adminAnalyticsStore.systemHealthStatus).toBe('healthy');
    });

    it.each([
      ['good', 'healthy'],
      ['degraded', 'degraded'],
      ['warning', 'degraded'],
      ['error', 'critical'],
      ['critical', 'critical'],
      ['unknown', 'unknown'],
    ])('systemHealthStatus maps backend "%s" to "%s"', async (backend, expected) => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(
        makeOverviewResponse({ systemHealth: backend })
      );
      await adminAnalyticsStore.loadOverview();
      expect(adminAnalyticsStore.systemHealthStatus).toBe(expected);
    });

    it('overallSuccessRate calculates from scraper analytics', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse()
      );
      await adminAnalyticsStore.loadScraperAnalytics();

      // successfulRuns=73, failedRuns=7, total=80, rate = 73/80 * 100 = 91.25
      expect(adminAnalyticsStore.overallSuccessRate).toBeCloseTo(91.25, 1);
    });

    it('overallSuccessRate returns 0 when no scraper data', () => {
      expect(adminAnalyticsStore.overallSuccessRate).toBe(0);
    });

    it('topPerformingScrapers returns sorted top 5', async () => {
      const scrapers = Array.from({ length: 7 }, (_, i) => ({
        scraperConfigurationId: i + 1,
        scraperName: `Scraper${i + 1}`,
        status: 'Active',
        responseTime: 100,
        throughput: 20,
        errorRate: i * 10,
        totalRuns: 10,
        successfulRuns: 10 - i,
        failedRuns: i,
        totalItemsScraped: 200,
        lastRun: '2025-01-01',
      }));
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(
        makeScraperAnalyticsResponse(scrapers)
      );

      await adminAnalyticsStore.loadScraperAnalytics();

      const top = adminAnalyticsStore.topPerformingScrapers;
      expect(top).toHaveLength(5);
      expect(top[0].successRate).toBeGreaterThanOrEqual(top[1].successRate);
    });

    it('criticalIssues filters high-severity issues', async () => {
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(
        makeQualityResponse({
          issues: [
            { type: 'Missing Price', count: 10, severity: 'high', description: 'fix1' },
            { type: 'Missing Description', count: 5, severity: 'low', description: 'fix2' },
            { type: 'Invalid Location', count: 8, severity: 'high', description: 'fix3' },
          ],
        })
      );

      await adminAnalyticsStore.loadQualityAnalytics();

      const critical = adminAnalyticsStore.criticalIssues;
      expect(critical).toHaveLength(2);
      expect(critical.map((i) => i.type)).toContain('Missing Price');
      expect(critical.map((i) => i.type)).toContain('Invalid Location');
    });

    describe('performanceStatus', () => {
      it('returns unknown when no performance data', () => {
        expect(adminAnalyticsStore.performanceStatus).toBe('unknown');
      });

      it('returns good for normal metrics', async () => {
        vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(
          makePerformanceResponse({ systemLoad: 30, memoryUsage: 50, errorRate: 0.1 })
        );
        await adminAnalyticsStore.loadPerformanceAnalytics();
        expect(adminAnalyticsStore.performanceStatus).toBe('good');
      });

      it('returns warning for elevated metrics', async () => {
        vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(
          makePerformanceResponse({ systemLoad: 65, memoryUsage: 50, errorRate: 0.1 })
        );
        await adminAnalyticsStore.loadPerformanceAnalytics();
        expect(adminAnalyticsStore.performanceStatus).toBe('warning');
      });

      it('returns critical for high error rate', async () => {
        vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(
          makePerformanceResponse({ systemLoad: 30, memoryUsage: 50, errorRate: 6 })
        );
        await adminAnalyticsStore.loadPerformanceAnalytics();
        expect(adminAnalyticsStore.performanceStatus).toBe('critical');
      });
    });
  });

  // loadAll

  describe('loadAll()', () => {
    it('loads all four sections in parallel', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(makeScraperAnalyticsResponse());
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(makeQualityResponse());
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(makePerformanceResponse());

      await adminAnalyticsStore.loadAll();

      expect(adminAnalyticsStore.overview).not.toBeNull();
      expect(adminAnalyticsStore.scraperAnalytics).not.toBeNull();
      expect(adminAnalyticsStore.qualityAnalytics).not.toBeNull();
      expect(adminAnalyticsStore.performanceAnalytics).not.toBeNull();
    });
  });

  // refresh

  describe('refresh()', () => {
    it('refreshes overview section', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());

      await adminAnalyticsStore.refresh('overview');

      expect(apiService.getAdminOverview).toHaveBeenCalled();
      expect(adminAnalyticsStore.overview).not.toBeNull();
    });

    it('refreshes scrapers section', async () => {
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(makeScraperAnalyticsResponse());

      await adminAnalyticsStore.refresh('scrapers');

      expect(apiService.getAdminScraperAnalytics).toHaveBeenCalled();
    });

    it('refreshes quality section', async () => {
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(makeQualityResponse());

      await adminAnalyticsStore.refresh('quality');

      expect(apiService.getAdminQualityAnalytics).toHaveBeenCalled();
    });

    it('refreshes performance section', async () => {
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(makePerformanceResponse());

      await adminAnalyticsStore.refresh('performance');

      expect(apiService.getAdminPerformanceAnalytics).toHaveBeenCalled();
    });
  });

  // getExportData

  describe('getExportData()', () => {
    it('returns snapshot of all analytics data', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValueOnce(makeOverviewResponse());
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValueOnce(makeScraperAnalyticsResponse());
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValueOnce(makeQualityResponse());
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValueOnce(makePerformanceResponse());

      await adminAnalyticsStore.loadAll();

      const exported = adminAnalyticsStore.getExportData();
      expect(exported.overview).not.toBeNull();
      expect(exported.scraperAnalytics).not.toBeNull();
      expect(exported.qualityAnalytics).not.toBeNull();
      expect(exported.performanceAnalytics).not.toBeNull();
      expect(exported.exportedAt).toBeDefined();
      expect(typeof exported.exportedAt).toBe('string');
    });

    it('returns nulls when no data has been loaded', () => {
      const exported = adminAnalyticsStore.getExportData();
      expect(exported.overview).toBeNull();
      expect(exported.scraperAnalytics).toBeNull();
    });
  });

  // Auto-refresh

  describe('auto-refresh', () => {
    beforeEach(() => {
      vi.useFakeTimers();
    });

    afterEach(() => {
      adminAnalyticsStore.stopAutoRefresh();
      vi.useRealTimers();
    });

    it('startAutoRefresh triggers loadAll on interval', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValue(makeOverviewResponse());
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValue(makeScraperAnalyticsResponse());
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValue(makeQualityResponse());
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValue(makePerformanceResponse());

      adminAnalyticsStore.startAutoRefresh(5000);

      await vi.advanceTimersByTimeAsync(5000);
      expect(apiService.getAdminOverview).toHaveBeenCalledTimes(1);

      await vi.advanceTimersByTimeAsync(5000);
      expect(apiService.getAdminOverview).toHaveBeenCalledTimes(2);
    });

    it('stopAutoRefresh prevents further calls', async () => {
      vi.mocked(apiService.getAdminOverview).mockResolvedValue(makeOverviewResponse());
      vi.mocked(apiService.getAdminScraperAnalytics).mockResolvedValue(makeScraperAnalyticsResponse());
      vi.mocked(apiService.getAdminQualityAnalytics).mockResolvedValue(makeQualityResponse());
      vi.mocked(apiService.getAdminPerformanceAnalytics).mockResolvedValue(makePerformanceResponse());

      adminAnalyticsStore.startAutoRefresh(5000);
      await vi.advanceTimersByTimeAsync(5000);
      const callCount = vi.mocked(apiService.getAdminOverview).mock.calls.length;

      adminAnalyticsStore.stopAutoRefresh();
      await vi.advanceTimersByTimeAsync(10000);

      expect(apiService.getAdminOverview).toHaveBeenCalledTimes(callCount);
    });
  });
});
