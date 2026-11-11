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

let mockUrl = new URL('http://localhost/admin');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin' },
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
    loadScrapers: vi.fn().mockResolvedValue(undefined)
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

// Mock child components
vi.mock('$lib/components/admin/DashboardMetrics.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/RecentActivity.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/SystemMetrics.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/LlmHealthCard.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/AlertsPanel.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/QuickActions.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/DatabaseStatus.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/RecentListings.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/FleetPerformanceChart.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/CargoVolumeChart.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/RecentScraperRunsTable.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/SchedulingConfigPanel.svelte', () => ({
  default: vi.fn()
}));

import { scraperStore } from '$lib/stores/scraperStore.svelte';
import AdminDashboard from '../../../routes/admin/+page.svelte';

describe('Admin Dashboard Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(scraperStore.loadScrapers).mockResolvedValue(undefined as any);
  });

  it('renders the loading spinner initially', async () => {
    // Make loadScrapers hang so loading stays true
    vi.mocked(scraperStore.loadScrapers).mockReturnValue(new Promise(() => {}) as any);
    render(AdminDashboard);
    await tick();
    // The component starts with loading=true, showing LoadingSpinner
    // Since LoadingSpinner is mocked, we cannot see its text, but loading state should be active
    // The admin-dashboard testid should NOT be present while loading
    expect(screen.queryByTestId('admin-dashboard')).toBeNull();
  });

  it('renders the dashboard after data loads', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    expect(scraperStore.loadScrapers).toHaveBeenCalled();
    await waitFor(() => {
      expect(screen.getByTestId('admin-dashboard')).toBeInTheDocument();
    });
  });

  it('displays the admin welcome title with user name', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      // AdminPage renders the page title in [data-testid="admin-page-title"]
      // and the description below it includes the welcome message.
      expect(screen.getByTestId('admin-page-title')).toHaveTextContent('Dashboard');
      expect(screen.getByText(/Welcome back, Admin/)).toBeInTheDocument();
    });
  });

  it('shows Refresh button', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Refresh' })).toBeInTheDocument();
    });
  });

  it('shows Deploy scraper link', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Deploy scraper')).toBeInTheDocument();
    });
  });

  it('displays the scraper status section', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByTestId('scraper-management')).toBeInTheDocument();
      expect(screen.getByText('Scraper status')).toBeInTheDocument();
    });
  });

  it('has navigation links to scraper management and system status', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Manage scrapers')).toBeInTheDocument();
      expect(screen.getByText('System status')).toBeInTheDocument();
    });
  });

  it('calls loadScrapers on refresh button click', async () => {
    vi.useRealTimers();
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Refresh' })).toBeInTheDocument();
    });

    vi.mocked(scraperStore.loadScrapers).mockClear();
    await fireEvent.click(screen.getByRole('button', { name: 'Refresh' }));
    await tick();
    await flushPromises();
    expect(scraperStore.loadScrapers).toHaveBeenCalled();
  });

  it('sets the page title correctly', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    // svelte:head sets document.title
    expect(document.title).toBe('Dashboard — SailNexus');
  });

  it('displays fleet performance and cargo volume sections', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Fleet performance')).toBeInTheDocument();
      expect(screen.getByText('Cargo volume')).toBeInTheDocument();
    });
  });

  it('displays time range selectors for charts', async () => {
    render(AdminDashboard);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      // The select dropdowns have these options
      expect(screen.getByText('Last 24 hours')).toBeInTheDocument();
      expect(screen.getByText('Last 7 days')).toBeInTheDocument();
      expect(screen.getByText('Last 30 days')).toBeInTheDocument();
    });
  });
});
