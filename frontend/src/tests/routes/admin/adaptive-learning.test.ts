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

let mockUrl = new URL('http://localhost/admin/adaptive-learning');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/adaptive-learning' },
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

vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

vi.mock('$lib/stores/adaptiveLearningStore.svelte', () => ({
  adaptiveLearningStore: {
    loadSystemStatistics: vi.fn().mockResolvedValue(undefined),
    loadScraperProfiles: vi.fn().mockResolvedValue(undefined),
    loadLearningEvents: vi.fn().mockResolvedValue(undefined),
    loadRulePerformances: vi.fn().mockResolvedValue(undefined),
    loadConfiguration: vi.fn().mockResolvedValue(undefined),
    updateConfiguration: vi.fn().mockResolvedValue(undefined),
    optimizeLearningRules: vi.fn().mockResolvedValue(undefined),
    get systemStats() {
      return { totalRules: 10, activeRules: 8, performanceScore: 0.85, totalApplications: 200 };
    },
    get learningEvents() { return []; },
    get recentEvents() { return []; },
    get scraperProfiles() { return []; },
    get rulePerformances() { return []; },
    get configuration() {
      return {
        learningRate: 0.1,
        confidenceThreshold: 0.7,
        maxRulesPerScraper: 50,
        autoOptimization: true,
        optimizationFrequency: 'weekly',
        performanceThreshold: 0.6
      };
    }
  }
}));

import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
import AdaptiveLearningPage from '../../../routes/admin/adaptive-learning/+page.svelte';

describe('Adaptive Learning Administration Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  // The adaptive-learning page is now just the dashboard tab content;
  // title/subtitle/tabs/data loading/error+loading state moved to the
  // parent +layout.svelte. Tests focus on the dashboard view itself.

  it('renders system statistics on the dashboard view', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('System statistics')).toBeInTheDocument();
      expect(screen.getByText('Active rules')).toBeInTheDocument();
      expect(screen.getByText('Performance')).toBeInTheDocument();
    });
  });

  it('shows the total learning events stat', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Total events')).toBeInTheDocument();
    });
  });

  it('shows the total adaptations stat', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      // After the Phase 3a UI refresh the dashboard stat is "Applications"
      // (renamed from "Total Adaptations") — same underlying store field
      // (totalApplications). Asserts the label is present.
      expect(screen.getByText('Applications')).toBeInTheDocument();
    });
  });

  it('shows recent learning events section', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Recent learning events')).toBeInTheDocument();
    });
  });

  it('shows no data message when no events', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('No recent events')).toBeInTheDocument();
    });
  });

  it('renders the active rules count from the store', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      // The mocked store reports 8 active rules. The Phase 3a
      // AdminStatCard renders the value in a sibling div under the
      // label — assert against the testid wrapper instead so the
      // assertion survives further markup tweaks.
      const card = screen.getByTestId('dashboard-stat-rules');
      expect(card.textContent).toContain('8');
    });
  });

  it('renders the avg performance value from the store as a percentage', async () => {
    render(AdaptiveLearningPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      // performanceScore: 0.85 → "85.0%"
      expect(screen.getByText('85.0%')).toBeInTheDocument();
    });
  });
});
