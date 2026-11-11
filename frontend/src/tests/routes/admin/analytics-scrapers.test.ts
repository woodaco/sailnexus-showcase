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

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/admin/analytics/scrapers');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/analytics/scrapers' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

const mockUser = {
  id: 'admin-1',
  email: 'admin@sailnexus.com',
  firstName: 'Admin',
  lastName: 'User',
  roles: ['Admin'],
  subscription: { plan: 'enterprise', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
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

vi.mock('$lib/stores/adminAnalyticsStore.svelte', () => ({
  adminAnalyticsStore: {
    scraperAnalytics: {
      totalRuns: 500,
      successfulRuns: 450,
      failedRuns: 50,
      averageRunTime: 180,
      // Per-scraper rows mirror the store's derived ScraperAnalytics shape
      // (scraperId / name / successRate / avgListingsPerRun / lastRun / status),
      // built from the flat ScraperAnalyticsDto in loadScraperAnalytics.
      scraperPerformance: [
        {
          scraperId: 1,
          name: 'YachtWorld Scraper',
          successRate: 95.0,
          avgListingsPerRun: 42,
          lastRun: '2026-02-20T10:00:00Z',
          status: 'Active'
        },
        {
          scraperId: 2,
          name: 'Boats.com Scraper',
          successRate: 88.5,
          avgListingsPerRun: 35,
          lastRun: '2026-02-20T11:00:00Z',
          status: 'Inactive'
        }
      ]
    },
    loading: { overview: false, scrapers: false, quality: false, performance: false },
    errors: { overview: null, scrapers: null, quality: null, performance: null },
    lastUpdated: {
      overview: null,
      scrapers: new Date('2026-02-20T12:00:00Z'),
      quality: null,
      performance: null
    },
    loadScraperAnalytics: vi.fn().mockResolvedValue(undefined)
  }
}));

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    on: vi.fn(),
    off: vi.fn()
  }
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: vi.fn()
}));

import ScrapersPage from '../../../routes/admin/analytics/scrapers/+page.svelte';
import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';

describe('Admin Analytics Scrapers Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('renders the scraper analytics heading', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Scraper analytics')).toBeInTheDocument();
  });

  it('sets the page title correctly', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Scraper Analytics');
  });

  it('displays the total runs card', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Total Runs')).toBeInTheDocument();
  });

  it('displays the successful runs card', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Successful Runs')).toBeInTheDocument();
  });

  it('displays the failed runs card', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Failed Runs')).toBeInTheDocument();
  });

  it('displays the avg run time card', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Avg Run Time')).toBeInTheDocument();
  });

  it('shows refresh and export buttons', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Refresh')).toBeInTheDocument();
    expect(screen.getByText('Export')).toBeInTheDocument();
  });

  it('calls loadScraperAnalytics on mount', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(adminAnalyticsStore.loadScraperAnalytics).toHaveBeenCalled();
  });

  it('shows scraper performance table', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Scraper Performance')).toBeInTheDocument();
    expect(screen.getByText('YachtWorld Scraper')).toBeInTheDocument();
    expect(screen.getByText('Boats.com Scraper')).toBeInTheDocument();
  });

  it('shows table column headers', async () => {
    render(ScrapersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Scraper')).toBeInTheDocument();
    expect(screen.getByText('Status')).toBeInTheDocument();
    expect(screen.getByText('Success Rate')).toBeInTheDocument();
    expect(screen.getByText('Avg Listings')).toBeInTheDocument();
    expect(screen.getByText('Last Run')).toBeInTheDocument();
  });
});
