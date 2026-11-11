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

// Mock Svelte 5 component helper
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/market-intelligence');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/market-intelligence' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  subscription: { plan: 'pro', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    get token() { return 'mock-token'; }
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

// Mock subscriptionStore so FeatureGate grants access to AI features
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    get usage() {
      return {
        canUseAI: true,
        canUseSMS: true,
        canExportCSV: true,
        canExportExcelPdf: true,
        canCreateScrapers: true,
        canAccessAPI: true
      };
    },
    get currentSubscription() { return { plan: 'pro', status: 'active' }; },
    get plans() { return []; },
    get billingHistory() { return []; },
    get upcomingBilling() { return null; },
    get paymentMethods() { return []; },
    get limitError() {
      return { visible: false, feature: '', currentUsage: 0, limit: 0, suggestedPlan: '', suggestedPlanName: '' };
    },
    fetchPlans: vi.fn().mockResolvedValue(undefined),
    fetchStatus: vi.fn().mockResolvedValue(undefined),
    fetchUsage: vi.fn().mockResolvedValue(undefined)
  }
}));

// Mock the MarketIntelligenceDashboard component (complex child with many dependencies)
vi.mock('$lib/components/semantic', () => ({
  MarketIntelligenceDashboard: makeMockComponent()
}));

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

// Helpers

async function renderMarketIntelligence() {
  const Page = (await import('../../../routes/app/market-intelligence/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Market Intelligence Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/market-intelligence');
  });

  describe('rendering', () => {
    it('renders the page container', { timeout: 30000 }, async () => {
      const { container } = await renderMarketIntelligence();
      expect(container.querySelector('.container-wide')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderMarketIntelligence();
      await waitFor(() => {
        expect(document.title).toBe('Market Intelligence — SailNexus');
      });
    });

    it('renders within the FeatureGate wrapper', async () => {
      const { container } = await renderMarketIntelligence();
      // When subscription has AI access, the content should be rendered (not locked)
      expect(container.querySelector('.container-wide')).toBeInTheDocument();
    });
  });

  describe('feature gating', () => {
    it('renders content when user has AI feature access', async () => {
      const { container } = await renderMarketIntelligence();
      // The container-wide wrapping the dashboard should be present
      expect(container.querySelector('.container-wide')).toBeInTheDocument();
    });
  });

  describe('page structure', () => {
    it('renders without errors', async () => {
      const { container } = await renderMarketIntelligence();
      expect(container).toBeTruthy();
    });

    it('does not show a locked feature card when user has access', async () => {
      const { container } = await renderMarketIntelligence();
      const lockedCard = container.querySelector('[data-testid^="feature-gate-locked"]');
      expect(lockedCard).not.toBeInTheDocument();
    });
  });
});
