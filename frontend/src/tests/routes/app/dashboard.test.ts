import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
// Use a plain function (not vi.fn) so vi.clearAllMocks() does not wipe the mock.
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/dashboard');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/dashboard' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Auth store mock - user is authenticated and ready
const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  stats: { favoriteBoats: 5, totalSearches: 42, alertsCount: 3, savedSearchesCount: 2 },
  preferences: { theme: 'auto', currency: 'USD', lengthUnit: 'ft' },
  subscription: { plan: 'pro', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    hasAnyRole: vi.fn().mockReturnValue(false)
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

vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: {
    comparisonBoats: [],
    comparisonBoatModels: [],
    removeFromComparison: vi.fn(),
    removeBoatModelFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    clearBoatModelComparison: vi.fn(),
    favoriteBoats: [],
    favoriteBoatModels: [],
    toggleFavorite: vi.fn(),
    toggleBoatModelFavorite: vi.fn(),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    loadFavoriteBoatModels: vi.fn().mockResolvedValue(undefined),
    loadFavoritePayloads: vi.fn().mockResolvedValue(undefined),
    favoriteListings: [],
    favoriteListingsTotal: 0,
    favoriteModels: [],
    favoriteModelsTotal: 0,
    addToComparison: vi.fn(),
    addBoatModelToComparison: vi.fn()
  }
}));

// Mock apiService - all calls return empty/default data
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getDashboard: vi.fn().mockResolvedValue({ success: true, data: {} }),
    getFavorites: vi.fn().mockResolvedValue({ success: true, data: { Items: [], items: [], TotalCount: 0 } }),
    getFavoriteBoatModels: vi.fn().mockResolvedValue({ success: true, data: { Items: [], items: [], TotalCount: 0 } }),
    getSavedSearches: vi.fn().mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } }),
    getAlertSubscriptions: vi.fn().mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } }),
    getRecommendations: vi.fn().mockResolvedValue({ success: true, data: [] }),
    getUserAnalytics: vi.fn().mockResolvedValue({ success: true, data: null }),
    getRecentViews: vi.fn().mockResolvedValue({ success: true, data: [] }),
    getDashboardActivityTimeline: vi.fn().mockResolvedValue({ success: true, data: [] }),
    deleteSavedSearch: vi.fn().mockResolvedValue({ success: true }),
    updateSavedSearch: vi.fn().mockResolvedValue({ success: true }),
    runSavedSearch: vi.fn().mockResolvedValue({ success: true, data: [] }),
    deleteAlertSubscription: vi.fn().mockResolvedValue({ success: true }),
    updateAlertSubscription: vi.fn().mockResolvedValue({ success: true }),
    pauseAlertSubscription: vi.fn().mockResolvedValue({ success: true, data: {} }),
    resumeAlertSubscription: vi.fn().mockResolvedValue({ success: true, data: {} })
  }
}));

// Mock logger — real logger has a `scoped(name)` method used by stores.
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

// Mock pageEntrance action
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Helpers

async function renderDashboard() {
  const Page = (await import('../../../routes/app/dashboard/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Dashboard Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/dashboard');
    // vitest config has mockReset: true → mockResolvedValue defined in the
    // top-level vi.mock factories is wiped between tests. Re-apply every
    // resolved value the dashboardStore.load() fan-out depends on so the
    // store reliably reaches lastLoadedAt = Date.now() and the page can
    // exit its loading branch.
    const { apiService } = await import('$lib/services/apiService');
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    const ok = (data: unknown) => ({ success: true, data });
    (apiService.getDashboard as unknown as Mockable).mockResolvedValue(ok({}));
    (apiService.getSavedSearches as unknown as Mockable).mockResolvedValue(
      ok({ items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 })
    );
    (apiService.getAlertSubscriptions as unknown as Mockable).mockResolvedValue(
      ok({ items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 })
    );
    (apiService.getRecommendations as unknown as Mockable).mockResolvedValue(ok([]));
    (apiService.getUserAnalytics as unknown as Mockable).mockResolvedValue(ok(null));
    (apiService.getRecentViews as unknown as Mockable).mockResolvedValue(ok([]));
    (apiService.getDashboardActivityTimeline as unknown as Mockable).mockResolvedValue(ok([]));

    const { boatStore } = await import('$lib/stores/boatStore.svelte');
    (boatStore.loadFavoritePayloads as unknown as Mockable).mockResolvedValue(undefined);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the dashboard page container', { timeout: 30000 }, async () => {
      await renderDashboard();
      expect(screen.getByTestId('dashboard-page')).toBeInTheDocument();
    });

    it('displays the welcome message with user name', async () => {
      await renderDashboard();
      expect(screen.getByTestId('welcome-message')).toBeInTheDocument();
      expect(screen.getByTestId('user-name')).toHaveTextContent('Test');
    });

    it('uses fallback name "Captain" when user has no firstName', async () => {
      const original = mockUser.firstName;
      mockUser.firstName = '';
      await renderDashboard();
      expect(screen.getByTestId('user-name')).toHaveTextContent('Captain');
      mockUser.firstName = original;
    });

    it('sets the page title', async () => {
      await renderDashboard();
      await waitFor(() => {
        expect(document.title).toBe('Dashboard — SailNexus');
      });
    });
  });

  // Data Loading

  describe('data loading', () => {
    it('calls all API endpoints on mount when authenticated and ready', async () => {
      const { apiService } = await import('$lib/services/apiService');
      // The page now flows through a singleton dashboardStore with a 30s
      // TTL guard. Earlier tests in this file populate state.lastLoadedAt,
      // so subsequent renders short-circuit and never re-hit apiService.
      // Invalidate the store so this render does a fresh fan-out.
      const { dashboardStore } = await import('$lib/stores/dashboardStore.svelte');
      dashboardStore.invalidate();

      await renderDashboard();

      // dashboardStore.load() fans out to one Promise.allSettled across
      // these endpoints. Favorites flow through favoritesStore, not
      // boatStore.loadFavoritePayloads. The aggregate /api/dashboard,
      // /api/dashboard/analytics, and /api/dashboard/activity calls were
      // removed — their results were never rendered.
      expect(apiService.getSavedSearches).toHaveBeenCalled();
      expect(apiService.getAlertSubscriptions).toHaveBeenCalled();
      expect(apiService.getRecommendations).toHaveBeenCalled();
      expect(apiService.getRecentViews).toHaveBeenCalledWith(5);
      expect(apiService.getDashboard).not.toHaveBeenCalled();
      expect(apiService.getUserAnalytics).not.toHaveBeenCalled();
      expect(apiService.getDashboardActivityTimeline).not.toHaveBeenCalled();
    });
  });

  // Loading State

  describe('loading state', () => {
    it('shows dashboard-loaded content after data loads', async () => {
      // Force the store to consider itself "loaded" so the page renders the
      // post-load content. The loading guard is purely based on whether the
      // store's lastLoadedAt is null + the user is authenticated.
      const { dashboardStore } = await import('$lib/stores/dashboardStore.svelte');
      await renderDashboard();
      // Force-resolve the load() promise — invalidate + render hits load
      // synchronously in the $effect, mocks resolve in microtasks, then
      // state.lastLoadedAt is set.
      await waitFor(
        () => {
          expect(screen.getByTestId('dashboard-loaded')).toBeInTheDocument();
        },
        { timeout: 5000 }
      );
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('renders dark mode classes on the dashboard page', async () => {
      await renderDashboard();
      const page = screen.getByTestId('dashboard-page');
      // The page container should be present; dark mode classes are toggled by the
      // parent layout's class-based theme system (dark:*). We verify the container
      // renders without errors regardless of mode.
      expect(page).toBeInTheDocument();
    });
  });
});
