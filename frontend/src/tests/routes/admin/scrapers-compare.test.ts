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
        url: new URL('http://localhost/admin/scrapers/compare'), params: {},
        route: { id: '/admin/scrapers/compare' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() {
      return {
        id: 'admin-1', email: 'admin@sailnexus.com',
        firstName: 'Admin', lastName: 'User', roles: ['Admin'],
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

vi.mock('$lib/stores/scraperStore.svelte', () => {
  const scrapers = [
    {
      id: 1, name: 'YachtWorld Scraper', description: 'Scrapes YachtWorld',
      targetUrl: 'https://www.yachtworld.com', isActive: true, status: 'Running',
      successfulRuns: 50, failedRuns: 2, totalItemsScraped: 1500,
      lastRun: '2026-02-20T10:00:00Z', intervalMinutes: 60, dataType: 'Sailboats'
    },
    {
      id: 2, name: 'BoatTrader Scraper', description: 'Scrapes BoatTrader',
      targetUrl: 'https://www.boattrader.com', isActive: true, status: 'Idle',
      successfulRuns: 30, failedRuns: 0, totalItemsScraped: 800,
      lastRun: '2026-02-19T15:00:00Z', intervalMinutes: 120, dataType: 'Motorboats'
    },
    {
      id: 3, name: 'SailboatListings Scraper', description: 'Scrapes SailboatListings',
      targetUrl: 'https://www.sailboatlistings.com', isActive: false, status: 'Error',
      successfulRuns: 5, failedRuns: 10, totalItemsScraped: 100,
      lastRun: null, intervalMinutes: 30, dataType: 'Sailboats'
    }
  ];
  return {
    scraperStore: {
      get scrapers() { return scrapers; },
      get loading() { return false; },
      get error() { return null; },
      get currentScraper() { return null; },
      loadScrapers: vi.fn().mockResolvedValue(undefined),
      loadScraperStatistics: vi.fn().mockResolvedValue({
        totalRuns: 50, totalItemsScraped: 1500, failedRuns: 2,
        averageRunTimeSeconds: 120
      })
    }
  };
});

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn(),
    scoped: () => ({ info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn() })
  }
}));

// Mock shadcn UI components
vi.mock('$lib/components/ui/select', () => ({
  Root: vi.fn(),
  Trigger: vi.fn(),
  Content: vi.fn(),
  Item: vi.fn()
}));

vi.mock('$lib/components/ui/checkbox', () => ({
  Checkbox: vi.fn()
}));

vi.mock('$lib/components/ui/tabs', () => ({
  Tabs: vi.fn(),
  TabsContent: vi.fn(),
  TabsList: vi.fn(),
  TabsTrigger: vi.fn()
}));

vi.mock('$lib/components/ui/progress', () => ({
  Progress: vi.fn()
}));

vi.mock('$lib/components/ui/alert', () => ({
  Alert: vi.fn(),
  AlertDescription: vi.fn()
}));

// Tests

import ComparePage from '../../../routes/admin/scrapers/compare/+page.svelte';

describe('Admin Scrapers Compare Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  async function renderPage() {
    const result = render(ComparePage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the comparison page', async () => {
    await renderPage();
    expect(screen.getByText('Scraper comparison')).toBeInTheDocument();
  });

  it('displays the page subtitle', async () => {
    await renderPage();
    expect(screen.getByText('Compare performance metrics across scrapers')).toBeInTheDocument();
  });

  it('renders scraper selection card', async () => {
    await renderPage();
    expect(screen.getByText('Select Scrapers to Compare')).toBeInTheDocument();
  });

  it('displays selection description', async () => {
    await renderPage();
    expect(screen.getByText('Choose up to 10 scrapers for detailed comparison')).toBeInTheDocument();
  });

  it('shows all scrapers for selection', async () => {
    await renderPage();
    expect(screen.getByText('YachtWorld Scraper')).toBeInTheDocument();
    expect(screen.getByText('BoatTrader Scraper')).toBeInTheDocument();
    expect(screen.getByText('SailboatListings Scraper')).toBeInTheDocument();
  });

  it('shows data type for each scraper', async () => {
    await renderPage();
    const sailboatLabels = screen.getAllByText('Sailboats');
    expect(sailboatLabels.length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText('Motorboats')).toBeInTheDocument();
  });

  it('shows empty state prompt when no scrapers selected', async () => {
    await renderPage();
    expect(screen.getByText('Select scrapers above to start comparing')).toBeInTheDocument();
  });

  it('calls loadScrapers on mount', async () => {
    await renderPage();
    const { scraperStore } = await import('$lib/stores/scraperStore.svelte');
    expect(scraperStore.loadScrapers).toHaveBeenCalled();
  });

  it('sets document title correctly', async () => {
    await renderPage();
    await waitFor(() => {
      expect(document.title).toBe('Scraper Comparison — SailNexus');
    });
  });
});
