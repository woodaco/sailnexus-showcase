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
        url: new URL('http://localhost/admin/scrapers/bulk'), params: {},
        route: { id: '/admin/scrapers/bulk' },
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
      lastRun: '2026-02-20T10:00:00Z', intervalMinutes: 60
    },
    {
      id: 2, name: 'BoatTrader Scraper', description: 'Scrapes BoatTrader',
      targetUrl: 'https://www.boattrader.com', isActive: true, status: 'Idle',
      successfulRuns: 30, failedRuns: 0, totalItemsScraped: 800,
      lastRun: '2026-02-19T15:00:00Z', intervalMinutes: 120
    },
    {
      id: 3, name: 'SailboatListings', description: 'Scrapes SailboatListings',
      targetUrl: 'https://www.sailboatlistings.com', isActive: false, status: 'Error',
      successfulRuns: 5, failedRuns: 10, totalItemsScraped: 100,
      lastRun: null, intervalMinutes: 30
    }
  ];
  return {
    scraperStore: {
      get scrapers() { return scrapers; },
      get loading() { return false; },
      get error() { return null; },
      loadScrapers: vi.fn().mockResolvedValue(undefined),
      bulkOperation: vi.fn().mockResolvedValue({ affectedCount: 2, failedCount: 0, details: [] }),
      startScraper: vi.fn().mockResolvedValue(true),
      stopScraper: vi.fn().mockResolvedValue(true),
      updateScraper: vi.fn().mockResolvedValue(true),
      deleteScraper: vi.fn().mockResolvedValue(true),
      createScraper: vi.fn().mockResolvedValue(true)
    }
  };
});

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn(),
    scoped: () => ({ info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn() })
  }
}));

// Let shadcn UI components render naturally via sveltekit plugin

// Tests

import BulkPage from '../../../routes/admin/scrapers/bulk/+page.svelte';

describe('Admin Scrapers Bulk Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  async function renderPage() {
    const result = render(BulkPage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the bulk management page', async () => {
    await renderPage();
    expect(screen.getByTestId('bulk-scraper-management')).toBeInTheDocument();
  });

  it('displays the page heading', async () => {
    await renderPage();
    expect(screen.getByText('Bulk scraper management')).toBeInTheDocument();
  });

  it('displays the page subtitle', async () => {
    await renderPage();
    expect(screen.getByText('Manage multiple scrapers at once')).toBeInTheDocument();
  });

  it('shows scraper count in list', async () => {
    await renderPage();
    expect(screen.getByText(/Scrapers \(3\)/)).toBeInTheDocument();
  });

  it('renders scraper items in the list', async () => {
    await renderPage();
    const items = screen.getAllByTestId('bulk-scraper-item');
    expect(items).toHaveLength(3);
  });

  it('displays each scraper name', async () => {
    await renderPage();
    expect(screen.getByText('YachtWorld Scraper')).toBeInTheDocument();
    expect(screen.getByText('BoatTrader Scraper')).toBeInTheDocument();
    expect(screen.getByText('SailboatListings')).toBeInTheDocument();
  });

  it('shows 0 selected badge initially', async () => {
    await renderPage();
    expect(screen.getByText('0 selected')).toBeInTheDocument();
  });

  it('sets page title correctly', async () => {
    await renderPage();
    await waitFor(() => {
      expect(document.title).toBe('Bulk Scraper Management — SailNexus');
    });
  });

  it('calls loadScrapers on mount', async () => {
    await renderPage();
    const { scraperStore } = await import('$lib/stores/scraperStore.svelte');
    expect(scraperStore.loadScrapers).toHaveBeenCalled();
  });

  it('displays search input for filtering', async () => {
    await renderPage();
    const searchInput = screen.getByPlaceholderText('Search scrapers...');
    expect(searchInput).toBeInTheDocument();
  });

  it('shows last run dates or Never run', async () => {
    await renderPage();
    expect(screen.getByText('Never run')).toBeInTheDocument();
  });
});
