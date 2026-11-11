import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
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

let mockUrl = new URL('http://localhost/app/favorites');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/favorites' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Auth store mock
const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  stats: { favoriteBoats: 0 },
  preferences: { theme: 'auto', currency: 'USD', lengthUnit: 'ft' }
};

let _isReady = true;
let _isAuthenticated = true;

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return _isReady; },
    get isAuthenticated() { return _isAuthenticated; },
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
    removeFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    favoriteBoats: [],
    toggleFavorite: vi.fn(),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    addToComparison: vi.fn(),
    bulkFailed: [],
    bulkRunning: false,
    bulkStatus: null,
    bulkUpdateStatus: vi.fn().mockResolvedValue({ ok: true }),
    retryFailedBulk: vi.fn().mockResolvedValue({ ok: true }),
    clearBulkFailed: vi.fn(),
    setFavoriteBoats: vi.fn(),
    setFavoriteBoatModels: vi.fn(),
    toggleBoatModelFavorite: vi.fn()
  }
}));

// Mock apiService
vi.mock('$lib/services/apiService', () => ({
  // The page's load/error handling does `err instanceof ApiError`, so the
  // mock must export a real ApiError class — otherwise the $effect that runs
  // loadFavorites throws "No ApiError export is defined".
  ApiError: class ApiError extends Error {
    statusCode: number;
    errorCode?: string;
    constructor(message: string, statusCode = 500, options?: { errorCode?: string }) {
      super(message);
      this.name = 'ApiError';
      this.statusCode = statusCode;
      this.errorCode = options?.errorCode;
    }
  },
  apiService: {
    // The page loads both favorites and favorite boat models through the
    // canonical paged-list helper getPaged(url, params), which returns an
    // unwrapped PagedResult<T>.
    getPaged: vi.fn().mockResolvedValue({
      items: [],
      totalCount: 0,
      page: 1,
      pageSize: 100,
      totalPages: 1
    }),
    getWatchScrapeStatus: vi.fn().mockResolvedValue({ success: true, data: null }),
    getNotificationPreferences: vi.fn().mockResolvedValue({ success: true, data: {} }),
    removeFavorite: vi.fn().mockResolvedValue({ success: true }),
    batchRemoveFavorites: vi.fn().mockResolvedValue({ success: true }),
    toggleFavoriteAlert: vi.fn().mockResolvedValue({ success: true }),
    removeFavoriteBoatModel: vi.fn().mockResolvedValue({ success: true })
  }
}));

// Mock logger
vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

// Mock pageEntrance action
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Helpers

async function renderFavorites() {
  const Page = (await import('../../../routes/app/favorites/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Favorites Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    _isReady = true;
    _isAuthenticated = true;
    mockUrl = new URL('http://localhost/app/favorites');
  });

  // Rendering

  describe('rendering', () => {
    it('renders the favorites page container', { timeout: 60000 }, async () => {
      await renderFavorites();
      expect(screen.getByTestId('favorites-page')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderFavorites();
      await waitFor(() => {
        expect(document.title).toBe('Favorite Boats — SailNexus');
      });
    });
  });

  // Data Loading

  describe('data loading', () => {
    it('loads favorites from /api/favorites on mount when authenticated', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderFavorites();

      expect(apiService.getPaged).toHaveBeenCalledWith(
        '/api/favorites',
        expect.objectContaining({ page: 1, pageSize: 100 })
      );
    });

    it('loads favorite boat models from /api/favorites/models on mount', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderFavorites();

      expect(apiService.getPaged).toHaveBeenCalledWith(
        '/api/favorites/models',
        expect.objectContaining({ page: 1, pageSize: 100 })
      );
    });
  });

  // Empty State

  describe('empty state', () => {
    it('renders the page with no favorite boats', async () => {
      await renderFavorites();
      // With no favorites data, the page should still render successfully
      expect(screen.getByTestId('favorites-page')).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('renders the favorites page container with gradient styling', async () => {
      await renderFavorites();
      const page = screen.getByTestId('favorites-page');
      // Verify the page element exists and has classes applied (gradient background)
      expect(page).toBeInTheDocument();
      expect(page.className.length).toBeGreaterThan(0);
    });
  });
});
