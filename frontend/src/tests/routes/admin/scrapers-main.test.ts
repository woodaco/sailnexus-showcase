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
        url: new URL('http://localhost/admin/scrapers'), params: {},
        route: { id: '/admin/scrapers' },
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

const _scraperData = [
  {
    id: 1, name: 'YachtWorld Scraper', description: 'Scrapes YachtWorld listings',
    targetUrl: 'https://www.yachtworld.com', isActive: true, status: 'Running',
    successfulRuns: 50, failedRuns: 2, totalItemsScraped: 1500,
    lastRun: '2026-02-20T10:00:00Z', intervalMinutes: 60
  },
  {
    id: 2, name: 'BoatTrader Scraper', description: 'Scrapes BoatTrader listings',
    targetUrl: 'https://www.boattrader.com', isActive: true, status: 'Idle',
    successfulRuns: 30, failedRuns: 0, totalItemsScraped: 800,
    lastRun: '2026-02-19T15:00:00Z', intervalMinutes: 120
  },
  {
    id: 3, name: 'SailboatListings Scraper', description: null,
    targetUrl: 'https://www.sailboatlistings.com', isActive: false, status: 'Error',
    successfulRuns: 5, failedRuns: 10, totalItemsScraped: 100,
    lastRun: '2026-02-18T08:00:00Z', intervalMinutes: 30
  }
];

vi.mock('$lib/stores/scraperStore.svelte', () => {
  const scrapers = [
    {
      id: 1, name: 'YachtWorld Scraper', description: 'Scrapes YachtWorld listings',
      targetUrl: 'https://www.yachtworld.com', isActive: true, status: 'Running',
      successfulRuns: 50, failedRuns: 2, totalItemsScraped: 1500,
      lastRun: '2026-02-20T10:00:00Z', intervalMinutes: 60
    },
    {
      id: 2, name: 'BoatTrader Scraper', description: 'Scrapes BoatTrader listings',
      targetUrl: 'https://www.boattrader.com', isActive: true, status: 'Idle',
      successfulRuns: 30, failedRuns: 0, totalItemsScraped: 800,
      lastRun: '2026-02-19T15:00:00Z', intervalMinutes: 120
    },
    {
      id: 3, name: 'SailboatListings Scraper', description: null,
      targetUrl: 'https://www.sailboatlistings.com', isActive: false, status: 'Error',
      successfulRuns: 5, failedRuns: 10, totalItemsScraped: 100,
      lastRun: '2026-02-18T08:00:00Z', intervalMinutes: 30
    }
  ];
  return {
    scraperStore: {
      get scrapers() { return scrapers; },
      get loading() { return false; },
      get error() { return null; },
      loadScrapers: vi.fn().mockResolvedValue(undefined),
      startScraper: vi.fn().mockResolvedValue(true),
      stopScraper: vi.fn().mockResolvedValue(true)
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
    get: vi.fn().mockResolvedValue({ success: true, data: {} })
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn(),
    scoped: () => ({ info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn() })
  }
}));

// Tests

import ScrapersPage from '../../../routes/admin/scrapers/+page.svelte';

describe('Admin Scrapers Main Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  async function renderPage() {
    const result = render(ScrapersPage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the page with correct title', async () => {
    await renderPage();
    expect(screen.getByTestId('admin-page-title')).toHaveTextContent('Scrapers');
  });

  it('renders the scraper management page container', async () => {
    await renderPage();
    expect(screen.getByTestId('scraper-management-page')).toBeInTheDocument();
  });

  it('displays stat cards with correct counts', async () => {
    await renderPage();
    const statsEl = screen.getByTestId('scraper-stats');
    expect(statsEl).toBeInTheDocument();
    // Total scrapers: 3
    expect(statsEl.textContent).toContain('3');
  });

  it('renders all scrapers in the list', async () => {
    await renderPage();
    const scraperItems = screen.getAllByTestId('scraper-item');
    expect(scraperItems).toHaveLength(3);
  });

  it('displays scraper names as links', async () => {
    await renderPage();
    const names = screen.getAllByTestId('scraper-name');
    expect(names[0]).toHaveTextContent('YachtWorld Scraper');
    expect(names[1]).toHaveTextContent('BoatTrader Scraper');
    expect(names[2]).toHaveTextContent('SailboatListings Scraper');
  });

  it('shows correct status badges for each scraper', async () => {
    await renderPage();
    const statuses = screen.getAllByTestId('scraper-status');
    expect(statuses[0]).toHaveTextContent('Running');
    expect(statuses[1]).toHaveTextContent('Idle');
    expect(statuses[2]).toHaveTextContent('Error');
  });

  it('shows stop button for running scrapers', async () => {
    await renderPage();
    // DataTable renders row actions in both desktop and mobile views,
    // so each running scraper produces 2 stop buttons (one per view).
    const stopBtns = screen.getAllByTestId('stop-scraper');
    expect(stopBtns.length).toBeGreaterThanOrEqual(1);
    expect(stopBtns[0]).toHaveTextContent('Stop');
  });

  it('shows run buttons for non-running scrapers', async () => {
    await renderPage();
    const startBtns = screen.getAllByTestId('start-scraper');
    // 2 non-running scrapers × 2 views = at least 2 buttons.
    expect(startBtns.length).toBeGreaterThanOrEqual(2);
  });

  it('has auto-refresh toggle defaulting to ON', async () => {
    await renderPage();
    const toggle = screen.getByTestId('auto-refresh-toggle');
    expect(toggle).toHaveTextContent('ON');
  });

  it('has a search input field', async () => {
    await renderPage();
    const searchInput = screen.getByTestId('scraper-search');
    expect(searchInput).toBeInTheDocument();
    expect(searchInput).toHaveAttribute('placeholder', 'Search scrapers by name or URL…');
  });

  it('has a new scraper button linking to the create page', async () => {
    await renderPage();
    const btn = screen.getByTestId('new-scraper-btn');
    expect(btn).toBeInTheDocument();
    expect(btn).toHaveAttribute('href', '/admin/scrapers/new');
  });

  it('has a refresh button', async () => {
    await renderPage();
    const btn = screen.getByTestId('refresh-scrapers-btn');
    expect(btn).toBeInTheDocument();
    expect(btn).toHaveTextContent('Refresh');
  });

  it('shows navigation links to bulk, compare, and extractions pages', async () => {
    await renderPage();
    expect(screen.getByText('Bulk actions')).toHaveAttribute('href', '/admin/scrapers/bulk');
    expect(screen.getByText('Compare')).toHaveAttribute('href', '/admin/scrapers/compare');
    expect(screen.getByText('Extraction')).toHaveAttribute('href', '/admin/scrapers/extractions');
  });
});
