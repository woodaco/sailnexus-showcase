import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
import { render, screen, cleanup } from '@testing-library/svelte';
import Page from '../+page.svelte';
import { apiService } from '$lib/services/apiService';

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

// Regression tests for the top-level "Price Trend" summary card
// (data-testid="market-stat-new-listings" in +page.svelte, lines 443-465).
// It reads marketTrends.priceChange directly (a signed percent; the up/down
// arrow is derived from the sign, see tabs/types.ts:25-27) and formats it with
// a leading '+' for positive values and `.toFixed(1) + '%'`. When priceChange
// is null it must show the "--" placeholder instead of crashing on `.toFixed`.

const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  subscription: { plan: 'pro', status: 'active' }
};

// onMount only loads data when isPro, and the whole KPI grid is gated on
// `{#if marketInsights}` — so mock authStore (isPro=true) plus the module mocks
// the page's other imports need under happy-dom.
vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/app/market-analysis'),
        params: {},
        route: { id: '/app/market-analysis' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    get isPro() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    get token() { return 'mock-token'; }
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(), error: vi.fn(), warning: vi.fn(),
    info: vi.fn(), boat: vi.fn(), clear: vi.fn(), add: vi.fn()
  },
  success: vi.fn(), error: vi.fn(), warning: vi.fn(),
  info: vi.fn(), boat: vi.fn(), clear: vi.fn()
}));

vi.mock('$lib/config', () => ({ config: { apiUrl: '' }, API_BASE_URL: '' }));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }),
    info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn()
  }
}));

const stableInsights = {
  totalListings: 1250,
  avgPrice: 185000,
  medianPrice: 165000,
  topMakes: { Beneteau: 320 }
};

// onMount → loadAllMarketData → Promise.all of four loads. Spy each at the
// service layer so no real fetch happens and, crucially, the ApiService GET
// dedupe cache (5s TTL, keyed by endpoint) can't bleed a prior test's trends
// promise into this one. priceChange varies per test.
function setupMocks(priceChange: number | null) {
  vi.spyOn(apiService, 'getMarketInsights').mockResolvedValue({
    success: true,
    data: stableInsights
  } as never);
  vi.spyOn(apiService, 'getMarketTrends').mockResolvedValue({
    success: true,
    data: { priceChange }
  } as never);
  vi.spyOn(apiService, 'getMarketSentiment').mockResolvedValue({
    success: true,
    data: { sentimentLabel: 'Bullish', sentimentScore: 0.82 }
  } as never);
  vi.spyOn(apiService, 'getInventoryAnalysis').mockResolvedValue({
    success: true,
    data: { totalInventory: 1250, averageDaysOnMarket: 45, turnoverRate: 0.15 }
  } as never);
}

function renderMarketPage(priceChange: number | null) {
  setupMocks(priceChange);
  return render(Page);
}

describe('Price Trend summary card', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  it('renders +5.3% with the up (green) visual state for priceChange 5.3', async () => {
    renderMarketPage(5.3);

    const card = await screen.findByTestId('market-stat-new-listings');
    expect(card.textContent).toContain('Price Trend');
    expect(card.textContent).toContain('+5.3%');
    // direction 'up' → TrendingUp icon colored text-green-600
    expect(card.innerHTML).toContain('text-green-600');
  });

  it('renders -2.1% with the down (red) visual state for priceChange -2.1', async () => {
    renderMarketPage(-2.1);

    const card = await screen.findByTestId('market-stat-new-listings');
    expect(card.textContent).toContain('-2.1%');
    // direction 'down' → TrendingDown icon colored text-red-600
    expect(card.innerHTML).toContain('text-red-600');
  });

  it('renders the "--" placeholder (no .toFixed crash) when priceChange is null', async () => {
    renderMarketPage(null);

    const card = await screen.findByTestId('market-stat-new-listings');
    expect(card.textContent).toContain('Price Trend');
    expect(card.textContent).toContain('--');
    expect(card.textContent).not.toContain('%');
  });
});
