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

let mockUrl = new URL('http://localhost/admin/subscriptions');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/subscriptions' },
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

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn()
  }
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: vi.fn()
}));

import SubscriptionsPage from '../../../routes/admin/subscriptions/+page.svelte';
import { apiService } from '$lib/services/apiService';

const mockStats = {
  total: 250,
  free: 100,
  basic: 80,
  pro: 50,
  enterprise: 20,
  monthlyRevenue: 15000,
  activeTrials: 12,
  churnRate: 3.5
};

describe('Admin Subscriptions Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    (apiService.get as ReturnType<typeof vi.fn>).mockResolvedValue({
      success: true,
      data: mockStats
    });
  });

  it('renders the subscription management heading', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Subscriptions')).toBeInTheDocument();
    });
  });

  it('sets the page title correctly', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Subscription Management');
  });

  it('loads subscription stats on mount', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    expect(apiService.get).toHaveBeenCalledWith('/api/admin/subscriptions/stats');
  });

  it('displays the total users stat', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Total Users')).toBeInTheDocument();
      expect(screen.getByText('250')).toBeInTheDocument();
    });
  });

  it('displays monthly revenue', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Monthly Revenue')).toBeInTheDocument();
      expect(screen.getByText('$15,000')).toBeInTheDocument();
    });
  });

  it('displays active trials', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Active Trials')).toBeInTheDocument();
      expect(screen.getByText('12')).toBeInTheDocument();
    });
  });

  it('displays churn rate', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Churn Rate')).toBeInTheDocument();
      expect(screen.getByText('3.5%')).toBeInTheDocument();
    });
  });

  it('shows subscription distribution section', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Subscription Distribution')).toBeInTheDocument();
    });
  });

  it('shows plan badges in distribution', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Free')).toBeInTheDocument();
      expect(screen.getByText('Basic')).toBeInTheDocument();
      expect(screen.getByText('Pro')).toBeInTheDocument();
      expect(screen.getByText('Enterprise')).toBeInTheDocument();
    });
  });

  it('shows management links section', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Subscription Plans')).toBeInTheDocument();
      expect(screen.getByText('User Subscriptions')).toBeInTheDocument();
    });
  });

  it('shows manage plans and manage users buttons', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Manage Plans')).toBeInTheDocument();
      expect(screen.getByText('Manage Users')).toBeInTheDocument();
    });
  });

  it('shows the page description', async () => {
    render(SubscriptionsPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Manage subscription plans and user subscriptions')).toBeInTheDocument();
    });
  });
});
