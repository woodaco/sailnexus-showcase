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

let mockUrl = new URL('http://localhost/admin/analytics/quality');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/analytics/quality' },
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
    // Flat DataQualityAnalyticsDto shape (src/lib/types/analytics.ts) —
    // the store assigns the wire body directly with no mapping layer.
    qualityAnalytics: {
      totalRecords: 2000,
      validRecords: 1750,
      incompleteRecords: 200,
      duplicateRecords: 50,
      overallScore: 87.5,
      dataCompleteness: 92.0,
      dataAccuracy: 88.3,
      dataConsistency: 85.0,
      issues: [
        { type: 'Missing Price', count: 120, severity: 'high', description: 'Listings without price data' },
        { type: 'Missing Images', count: 80, severity: 'medium', description: 'Listings without images' }
      ]
    },
    loading: { overview: false, scrapers: false, quality: false, performance: false },
    errors: { overview: null, scrapers: null, quality: null, performance: null },
    lastUpdated: {
      overview: null,
      scrapers: null,
      quality: new Date('2026-02-20T12:00:00Z'),
      performance: null
    },
    loadQualityAnalytics: vi.fn().mockResolvedValue(undefined)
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

import QualityPage from '../../../routes/admin/analytics/quality/+page.svelte';
import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';

describe('Admin Analytics Quality Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('renders the data quality monitoring heading', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Data quality')).toBeInTheDocument();
  });

  it('sets the page title correctly', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Data Quality Monitoring');
  });

  it('displays the quality score card', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Quality Score')).toBeInTheDocument();
    // "87.5%" appears in both the overview card and the quality metrics tab
    const scoreElements = screen.getAllByText('87.5%');
    expect(scoreElements.length).toBeGreaterThanOrEqual(1);
  });

  it('displays the total records card', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    // "Total Records" appears in both the overview card and the data summary tab
    const totalRecordsElements = screen.getAllByText('Total Records');
    expect(totalRecordsElements.length).toBeGreaterThanOrEqual(1);
  });

  it('displays the valid records card', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    // "Valid Records" appears in both the overview card and the data summary tab
    const validRecordsElements = screen.getAllByText('Valid Records');
    expect(validRecordsElements.length).toBeGreaterThanOrEqual(1);
  });

  it('displays the active issues card', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Active Issues')).toBeInTheDocument();
  });

  it('shows refresh and export buttons', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    const refreshElements = screen.getAllByText('Refresh');
    expect(refreshElements.length).toBeGreaterThanOrEqual(1);
    expect(screen.getByText('Export')).toBeInTheDocument();
  });

  it('calls loadQualityAnalytics on mount', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(adminAnalyticsStore.loadQualityAnalytics).toHaveBeenCalled();
  });

  it('shows the overview tab with data summary', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Data Summary')).toBeInTheDocument();
    expect(screen.getByText('Quality Metrics')).toBeInTheDocument();
  });

  it('displays quality metric breakdowns', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Data Completeness')).toBeInTheDocument();
    expect(screen.getByText('Data Accuracy')).toBeInTheDocument();
    expect(screen.getByText('Data Consistency')).toBeInTheDocument();
  });

  it('shows tab navigation with overview and issues tabs', async () => {
    render(QualityPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('Overview')).toBeInTheDocument();
    expect(screen.getByText('Issues')).toBeInTheDocument();
  });
});
