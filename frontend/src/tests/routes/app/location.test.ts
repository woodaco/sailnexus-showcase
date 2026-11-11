import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/svelte';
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

// Mock component helper
// In Svelte 5, compiled component default exports are constructor functions.
// We need a callable function so Svelte can instantiate the mock component.
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/app/location'),
        params: {},
        route: { id: '/app/location' },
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
vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return { id: 'user-123', email: 'test@sailnexus.com', firstName: 'Test', lastName: 'User', roles: ['User'] }; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false)
  }
}));

// Mock logger
vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn(),
      log: vi.fn(),
      scoped: vi.fn(() => scopedLogger)
    }
  };
});

// Mock cn utility
vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

// Card UI components render naturally in happy-dom (no need to mock)

// Mock LocationIntelligencePanel child component
vi.mock('$lib/components/location/LocationIntelligencePanel.svelte', () => ({
  default: makeMockComponent()
}));

// Helpers

async function renderLocation() {
  const Page = (await import('../../../routes/app/location/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Location Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    // Mock geolocation API
    Object.defineProperty(navigator, 'geolocation', {
      value: {
        getCurrentPosition: vi.fn((success) => {
          success({ coords: { latitude: 39.0, longitude: -76.5 } });
        })
      },
      writable: true,
      configurable: true
    });
  });

  // Rendering

  describe('rendering', () => {
    it('renders the location page container', { timeout: 30000 }, async () => {
      await renderLocation();
      const container = document.querySelector('.container-wide');
      expect(container).toBeInTheDocument();
    });

    it('renders the page heading', async () => {
      await renderLocation();
      expect(screen.getByText('Location Intelligence')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderLocation();
      expect(screen.getByText(/Discover market hotspots/)).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderLocation();
      const titleElements = document.querySelectorAll('title');
      const hasTitle = Array.from(titleElements).some(t => t.textContent?.includes('Location Intelligence'));
      expect(hasTitle).toBe(true);
    });
  });

  // Location Features

  describe('location features', () => {
    it('requests geolocation on mount', async () => {
      await renderLocation();
      expect(navigator.geolocation.getCurrentPosition).toHaveBeenCalled();
    });

    it('redirects to login when not authenticated', async () => {
      const { authStore } = await import('$lib/stores/authStore.svelte');
      Object.defineProperty(authStore, 'isAuthenticated', { get: () => false, configurable: true });

      const { goto } = await import('$app/navigation');
      await renderLocation();
      // The login redirect now preserves the originating path so the user
      // returns to /app/location after authenticating.
      expect(goto).toHaveBeenCalledWith('/login?redirect=%2Fapp%2Flocation');

      // Restore
      Object.defineProperty(authStore, 'isAuthenticated', { get: () => true, configurable: true });
    });

    it('handles geolocation error gracefully', async () => {
      Object.defineProperty(navigator, 'geolocation', {
        value: {
          getCurrentPosition: vi.fn((_success, error) => {
            error(new Error('Denied'));
          })
        },
        writable: true,
        configurable: true
      });

      await renderLocation();
      // Should show location notice when geolocation fails
      expect(screen.getByText('Location Notice')).toBeInTheDocument();
    });

    it('renders the page even when geolocation is unavailable', async () => {
      // happy-dom's navigator always has geolocation on the prototype chain,
      // so we test the functional error path (geolocation error callback)
      // rather than the missing API branch. Verifying the component renders.
      Object.defineProperty(navigator, 'geolocation', {
        value: {
          getCurrentPosition: vi.fn((_success, error) => {
            error({ code: 2, message: 'Position unavailable' });
          })
        },
        writable: true,
        configurable: true
      });

      await renderLocation();
      // Page still renders with the heading
      expect(screen.getByText('Location Intelligence')).toBeInTheDocument();
      // Error path triggers Location Notice
      expect(screen.getByText('Location Notice')).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('renders heading with no dark-specific styling conflict', async () => {
      await renderLocation();
      const heading = screen.getByText('Location Intelligence');
      expect(heading.tagName).toBe('H1');
    });
  });
});
