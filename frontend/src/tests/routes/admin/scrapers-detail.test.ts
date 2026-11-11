import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/admin/scrapers/1'),
        params: { id: '1' },
        route: { id: '/admin/scrapers/[id]' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$app/state', () => ({
  page: {
    params: { id: '1' },
    url: new URL('http://localhost/admin/scrapers/1')
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() {
      return {
        id: 'admin-1', email: 'admin@sailnexus.com',
        firstName: 'Admin', lastName: 'User', roles: ['Admin', 'SuperAdmin'],
        subscription: { plan: 'enterprise', status: 'active' }
      };
    },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(true),
    get token() { return 'mock-admin-token'; }
  }
}));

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

// Shared fixtures — declared via vi.hoisted so they're available when the
// vi.mock factory runs (vitest hoists vi.mock to the top of the file) and
// also accessible from beforeEach to re-apply return values after vitest's
// mockReset: true / restoreMocks: true config wipes mock implementations
// between tests.
const fixtures = vi.hoisted(() => ({
  scraper: {
    id: 1, name: 'YachtWorld Scraper', description: 'Scrapes YachtWorld listings',
    targetUrl: 'https://www.yachtworld.com/boats-for-sale', isActive: true, status: 'Idle',
    successfulRuns: 50, failedRuns: 2, totalItemsScraped: 1500,
    lastRun: '2026-02-20T10:00:00Z', nextRun: '2026-02-20T11:00:00Z',
    intervalMinutes: 60, scheduleCron: '0 */1 * * *', dataType: 'Sailboats',
    browserConfig: { headless: true }, config: { maxPages: 10 },
    discoveryConfig: null, domainConfig: null, extractionConfig: null, boatSpecsSchema: null
  },
  runs: [
    { id: 101, scraperConfigurationId: 1, startTime: '2026-02-20T10:00:00Z', status: 'Completed', itemsProcessed: 25, duration: { totalSeconds: 120 } },
    { id: 102, scraperConfigurationId: 1, startTime: '2026-02-20T09:00:00Z', status: 'Completed', itemsProcessed: 20, duration: { totalSeconds: 90 } },
    { id: 103, scraperConfigurationId: 1, startTime: '2026-02-20T08:00:00Z', status: 'Failed', itemsProcessed: 0, duration: { totalSeconds: 30 } }
  ],
  statistics: { totalRuns: 52, totalItemsScraped: 1500 }
}));

vi.mock('$lib/stores/scraperStore.svelte', () => {
  return {
    scraperStore: {
      get currentScraper() { return fixtures.scraper; },
      get scrapers() { return [fixtures.scraper]; },
      get loading() { return false; },
      get error() { return null; },
      // Maps expected by the page's $derived blocks that iterate progress
      get detailedProgress() { return new Map(); },
      get activeProgress() { return new Map(); },
      get progressHistory() { return []; },
      get activeScrapers() { return []; },
      // Async methods — return values are re-applied per test in beforeEach
      // because vitest's global mockReset: true wipes mockResolvedValue between tests.
      loadScraper: vi.fn(),
      loadScrapers: vi.fn(),
      loadScraperRuns: vi.fn(),
      loadScraperStatistics: vi.fn(),
      startScraper: vi.fn(),
      stopScraper: vi.fn(),
      deleteScraper: vi.fn(),
      updateScraper: vi.fn(),
      updateDetailedProgress: vi.fn(),
      clearDetailedProgress: vi.fn(),
      clearAllProgress: vi.fn(),
      // Run-group SignalR helpers used by the page's $effect
      joinRunGroup: vi.fn(),
      leaveRunGroup: vi.fn()
    }
  };
});

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    on: vi.fn(),
    off: vi.fn()
  }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    post: vi.fn().mockResolvedValue({ success: true }),
    get: vi.fn().mockResolvedValue({ success: true, data: {} }),
    getSystemMetrics: vi.fn().mockResolvedValue({
      success: true,
      data: {
        collectedAt: new Date().toISOString(),
        process: { processCpuPercent: 30, processMemoryBytes: 0, gcHeapBytes: 0, threadCount: 12, uptimeSeconds: 0 },
        containers: { available: false, items: [] },
        hangfire: null,
        redis: null,
        sql: null
      }
    }),
    getScraperPerformance: vi.fn().mockResolvedValue({
      success: true,
      data: { summary: { avgResponseTime: 0.5 }, hourlyMetrics: [] }
    })
  }
}));

vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn(),
      scoped: vi.fn(() => scopedLogger),
      api: vi.fn()
    }
  };
});

// Mock child components that are complex
vi.mock('$lib/components/admin/JsonEditor.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/admin/ScraperChart.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/admin/RunHistoryTable.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/admin/LogViewer.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/admin/PerformanceMetrics.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/admin/HealthIndicator.svelte', () => ({ default: vi.fn() }));

// Mock shadcn UI components
vi.mock('$lib/components/ui/separator', () => ({ Separator: vi.fn() }));
vi.mock('$lib/components/ui/sheet', () => ({
  Sheet: vi.fn(),
  SheetContent: vi.fn(),
  SheetDescription: vi.fn(),
  SheetHeader: vi.fn(),
  SheetTitle: vi.fn(),
  SheetTrigger: vi.fn()
}));
vi.mock('$lib/components/ui/alert-dialog', () => ({
  Root: vi.fn(),
  Content: vi.fn(),
  Header: vi.fn(),
  Title: vi.fn(),
  Description: vi.fn(),
  Footer: vi.fn(),
  Cancel: vi.fn(),
  Action: vi.fn()
}));
vi.mock('$lib/components/ui/tabs', () => ({
  Tabs: vi.fn(),
  TabsContent: vi.fn(),
  TabsList: vi.fn(),
  TabsTrigger: vi.fn()
}));
vi.mock('$lib/components/ui/progress', () => ({ Progress: vi.fn() }));
vi.mock('$lib/components/ui/alert', () => ({
  Alert: vi.fn(),
  AlertDescription: vi.fn()
}));

// Tests

import DetailPage from '../../../routes/admin/scrapers/[id]/+page.svelte';

describe('Admin Scraper Detail Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    // Re-apply mock return values — vitest's global mockReset: true /
    // restoreMocks: true config wipes these between tests, which previously
    // caused loadScraperRuns to return undefined and crash the page's
    // activeRunId $derived block with "Cannot read properties of undefined
    // (reading 'find')".
    const { scraperStore } = await import('$lib/stores/scraperStore.svelte');
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (scraperStore.loadScraper as unknown as Mockable).mockResolvedValue(undefined);
    (scraperStore.loadScrapers as unknown as Mockable).mockResolvedValue(undefined);
    (scraperStore.loadScraperRuns as unknown as Mockable).mockResolvedValue(fixtures.runs);
    (scraperStore.loadScraperStatistics as unknown as Mockable).mockResolvedValue(fixtures.statistics);
    (scraperStore.startScraper as unknown as Mockable).mockResolvedValue(true);
    (scraperStore.stopScraper as unknown as Mockable).mockResolvedValue(true);
    (scraperStore.deleteScraper as unknown as Mockable).mockResolvedValue(true);
    (scraperStore.updateScraper as unknown as Mockable).mockResolvedValue(true);
  });

  async function renderPage() {
    const result = render(DetailPage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the scraper name in the page header', async () => {
    await renderPage();
    // The name appears in both the AdminPage title and the breadcrumb,
    // so multiple matches are expected — assert at least one is present.
    expect(screen.getAllByText('YachtWorld Scraper').length).toBeGreaterThanOrEqual(1);
  });

  it('displays the scraper description', async () => {
    await renderPage();
    expect(screen.getByText('Scrapes YachtWorld listings')).toBeInTheDocument();
  });

  it('shows the scraper status badge', async () => {
    await renderPage();
    expect(screen.getByText('Idle')).toBeInTheDocument();
  });

  it('shows key metric cards', async () => {
    await renderPage();
    expect(screen.getByText('Total Items')).toBeInTheDocument();
    expect(screen.getByText('Success Rate')).toBeInTheDocument();
    expect(screen.getByText('Response Time')).toBeInTheDocument();
    expect(screen.getByText('Requests/Min')).toBeInTheDocument();
  });

  it('displays total items scraped', async () => {
    await renderPage();
    expect(screen.getByText('1,500')).toBeInTheDocument();
  });

  it('calculates and displays success rate', async () => {
    await renderPage();
    // 50 / (50+2) * 100 = 96%
    expect(screen.getByText('96%')).toBeInTheDocument();
  });

  it('shows start button when scraper is idle', async () => {
    await renderPage();
    expect(screen.getByText('Start')).toBeInTheDocument();
  });

  it('shows edit link (configuration lives under the Edit flow)', async () => {
    // The separate "Configure" button was consolidated into the Edit flow
    // that links to /admin/scrapers/{id}/edit.
    await renderPage();
    expect(screen.getByText('Edit')).toBeInTheDocument();
  });

  it('shows edit button with link', async () => {
    await renderPage();
    expect(screen.getByText('Edit')).toBeInTheDocument();
  });

  it('shows delete button for SuperAdmin users', async () => {
    await renderPage();
    expect(screen.getByText('Delete')).toBeInTheDocument();
  });

  it('calls loadScraper on mount', async () => {
    await renderPage();
    const { scraperStore } = await import('$lib/stores/scraperStore.svelte');
    expect(scraperStore.loadScraper).toHaveBeenCalled();
  });

  it('sets document title with scraper name', async () => {
    await renderPage();
    await waitFor(() => {
      expect(document.title).toContain('YachtWorld Scraper');
    });
  });
});
