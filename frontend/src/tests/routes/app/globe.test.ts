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

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/app/globe'),
        params: {},
        route: { id: '/app/globe' },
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

// Boat store mock
vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: {
    get boatListings() { return [{ id: 1 }]; },
    loadInitialData: vi.fn().mockResolvedValue(undefined),
    searchBoatListings: vi.fn().mockResolvedValue(undefined),
    // Called from the globe page's onDestroy (T-0650); without it the unmount
    // throws an unhandled TypeError that fails the vitest run's exit code.
    abortBoatListingsSearch: vi.fn()
  }
}));

// Mock logger
vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

// Mock child components that have complex dependencies (WebGL, etc.)
// In Svelte 5, compiled component default exports are functions.
// We need to provide a callable that returns an empty fragment.
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

vi.mock('$lib/components/GlobeExplorer.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/common/ErrorBoundary.svelte', () => ({
  default: makeMockComponent()
}));

// Helpers

async function renderGlobe() {
  const Page = (await import('../../../routes/app/globe/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Globe Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();

    const { boatStore } = await import('$lib/stores/boatStore.svelte');
    vi.mocked(boatStore.loadInitialData).mockResolvedValue(undefined as any);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the globe page container', { timeout: 30000 }, async () => {
      await renderGlobe();
      // The page uses a gradient background container
      const container = document.querySelector('.bg-gradient-to-b');
      expect(container).toBeInTheDocument();
    });

    it('sets the document title', async () => {
      await renderGlobe();
      expect(document.title).toBe('Globe Explorer — SailNexus');
    });

  });

  // Data Loading

  describe('data loading', () => {
    it('loads a large page of boats on mount', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      await renderGlobe();
      expect(boatStore.searchBoatListings).toHaveBeenCalledWith(
        expect.objectContaining({ pageSize: 500 })
      );
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('uses dark-friendly navy/ocean gradient background', async () => {
      await renderGlobe();
      const container = document.querySelector('.from-navy-950');
      expect(container).toBeInTheDocument();
    });
  });
});
