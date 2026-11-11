import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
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

let mockUrl = new URL('http://localhost/admin/analytics');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/analytics' },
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

vi.mock('$lib/stores/scraperStore.svelte', () => ({
  scraperStore: {
    get scrapers() { return []; },
    get loading() { return false; },
    get totalScrapersCount() { return 5; },
    get activeScrapersCount() { return 3; },
    get totalItemsToday() { return 12; },
    get recentErrorsCount() { return 2; },
    loadScrapers: vi.fn().mockResolvedValue(undefined)
  }
}));

vi.mock('$lib/stores/adminAnalyticsStore.svelte', () => ({
  adminAnalyticsStore: {
    // Flat AdminAnalyticsOverview — mirrors DTOs/Analytics/AdminAnalyticsOverview.cs
    overview: {
      totalScrapers: 10,
      activeScrapers: 5,
      totalRuns: 300,
      successfulRuns: 280,
      successRate: 92,
      totalItemsToday: 42,
      itemsThisWeek: 500,
      recentErrors: 3,
      totalListings: 1500,
      newListingsToday: 25,
      systemHealth: 'good',
      uptime: 99.9,
      dataQualityScore: 85,
      totalItemsProcessed: 100000,
      avgResponseTimeSeconds: 12.5,
      runningScrapers: 2,
      itemsYesterday: 38,
      successRateLastWeek: 90,
      alertsLastHour: 0
    },
    get isLoading() { return false; },
    // systemHealthStatus collapses backend "good" onto the badge's "healthy".
    get overallSuccessRate() { return 92; },
    get systemHealthStatus() { return 'healthy'; },
    get performanceStatus() { return 'good'; },
    get recentErrorsCount() { return 3; },
    // topPerformingScrapers items: { scraperId, name, successRate, avgListingsPerRun, lastRun, status }
    get topPerformingScrapers() { return [
      { scraperId: 1, name: 'Boats.com', successRate: 95, avgListingsPerRun: 45, lastRun: '2026-02-20T12:00:00Z', status: 'Active' }
    ]; },
    get criticalIssues() { return []; },
    // Flat PerformanceAnalyticsDto — mirrors DTOs/Analytics/PerformanceMetrics.cs
    performanceAnalytics: {
      period: '7d',
      averageRunSeconds: 150,
      p95RunSeconds: 800,
      p99RunSeconds: 1200,
      throughput: 45,
      errorRate: 1.5,
      runsPerDay: 12,
      systemLoad: 40,
      memoryUsage: 55,
      diskUsage: 35,
      uptimeSeconds: 86400,
      scraperPerformance: []
    },
    // Flat DataQualityAnalyticsDto — mirrors DTOs/Analytics/DataQualityAnalyticsDto.cs
    qualityAnalytics: {
      totalRecords: 1500,
      validRecords: 1400,
      incompleteRecords: 60,
      duplicateRecords: 36,
      overallScore: 85,
      dataCompleteness: 92.5,
      dataAccuracy: 88.3,
      dataConsistency: 90.1,
      issues: []
    },
    lastUpdated: {
      overview: new Date('2026-02-20T12:00:00Z'),
      scrapers: null,
      quality: null,
      performance: null
    },
    loading: { overview: false, scrapers: false, quality: false, performance: false },
    errors: { overview: null, scrapers: null, quality: null, performance: null },
    loadAll: vi.fn().mockResolvedValue(undefined),
    startAutoRefresh: vi.fn(),
    stopAutoRefresh: vi.fn()
  }
}));

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    on: vi.fn(),
    off: vi.fn()
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

// Mock child components
vi.mock('$lib/components/admin/DataVolumeChart.svelte', () => ({
  default: vi.fn()
}));

import AnalyticsPage from '../../../routes/admin/analytics/+page.svelte';
import { scraperStore } from '$lib/stores/scraperStore.svelte';
import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';

describe('Admin Analytics Main Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('renders the analytics overview heading', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByTestId('admin-page-title')).toHaveTextContent('Analytics');
  });

  it('sets the page title correctly', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Analytics Overview');
  });

  it('displays the total scrapers metric card', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Total Scrapers')).toBeInTheDocument();
  });

  it('displays the success rate metric card', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Success Rate')).toBeInTheDocument();
  });

  it('displays the total listings metric card', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Total Listings')).toBeInTheDocument();
  });

  it('displays the data quality metric card', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Data Quality')).toBeInTheDocument();
  });

  it('shows the refresh button', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Refresh')).toBeInTheDocument();
  });

  it('calls loadAll on mount', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(adminAnalyticsStore.loadAll).toHaveBeenCalled();
  });

  it('calls loadScrapers on mount', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(scraperStore.loadScrapers).toHaveBeenCalled();
  });

  it('shows quick action buttons', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Quick Actions')).toBeInTheDocument();
    expect(screen.getByText('Scraper Dashboard')).toBeInTheDocument();
    expect(screen.getByText('System Status')).toBeInTheDocument();
    expect(screen.getByText('Scheduling')).toBeInTheDocument();
  });

  it('displays top performing scrapers section', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Top Performing Scrapers')).toBeInTheDocument();
    expect(screen.getByText('Boats.com')).toBeInTheDocument();
  });

  it('shows the system health badge', async () => {
    render(AnalyticsPage);
    await tick();
    await flushPromises();
    await tick();
    // The badge now renders just the systemHealthStatus value, which
    // collapses the backend "good" vocabulary onto the badge's "healthy".
    expect(screen.getByText(/healthy/)).toBeInTheDocument();
  });
});
