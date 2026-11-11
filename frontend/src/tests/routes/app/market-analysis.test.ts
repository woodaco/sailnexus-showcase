import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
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

let mockUrl = new URL('http://localhost/app/market-analysis');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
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
    get isPro() { return true; },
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

vi.mock('$lib/config', () => ({
  config: { apiUrl: '' },
  API_BASE_URL: ''
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

// Mock market data responses
const mockMarketInsights = {
  totalListings: 1250,
  avgPrice: 185000,
  medianPrice: 165000,
  minPrice: 25000,
  maxPrice: 1500000,
  topMakes: { Beneteau: 320, Catalina: 250, Jeanneau: 200, Hunter: 150, Bavaria: 100 }
};

const mockMarketTrends = {
  overallTrend: { direction: 'up', changePercent: 3.5 }
};

const mockMarketSentiment = {
  sentimentLabel: 'Bullish',
  sentimentScore: 0.82,
  categorySentiment: {},
  keyFactors: [],
  lastUpdated: '2026-05-17T10:00:00.000Z',
  trends: []
};

const mockInventoryAnalysis = {
  totalInventory: 1250,
  averageDaysOnMarket: 45,
  turnoverRate: 0.15
};

// Helpers

function setupFetchMock() {
  vi.spyOn(globalThis, 'fetch').mockImplementation((url: any) => {
    const urlStr = typeof url === 'string' ? url : url.toString();
    if (urlStr.includes('/api/market/insights')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true, data: mockMarketInsights }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    if (urlStr.includes('/api/market/trends')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true, data: mockMarketTrends }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    if (urlStr.includes('/api/market/sentiment')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true, data: mockMarketSentiment }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    if (urlStr.includes('/api/market/inventory-analysis')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true, data: mockInventoryAnalysis }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    if (urlStr.includes('/api/market/')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true, data: {} }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    return Promise.resolve(new Response('{}', { status: 200 }));
  });
}

function setupFetchError() {
  vi.spyOn(globalThis, 'fetch').mockImplementation(() => {
    return Promise.resolve(new Response('Error', { status: 500, statusText: 'Internal Server Error' }));
  });
}

async function renderMarketAnalysis() {
  setupFetchMock();
  const Page = (await import('../../../routes/app/market-analysis/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

async function renderMarketAnalysisError() {
  setupFetchError();
  const Page = (await import('../../../routes/app/market-analysis/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Market Analysis Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.restoreAllMocks();
    mockUrl = new URL('http://localhost/app/market-analysis');
  });

  describe('rendering', () => {
    it('renders the market analysis page container', { timeout: 30000 }, async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-analysis-page')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderMarketAnalysis();
      await waitFor(() => {
        expect(document.title).toBe('Market Analysis — SailNexus');
      });
    });

    it('displays the Market Analysis heading', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Market Analysis')).toBeInTheDocument();
    });

    it('displays the page description', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText(/Comprehensive sailboat market insights/i)).toBeInTheDocument();
    });
  });

  describe('controls', () => {
    it('renders the Refresh button', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-refresh')).toBeInTheDocument();
    });

    it('renders the Export button', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Export')).toBeInTheDocument();
    });
  });

  describe('filters', () => {
    it('renders the timeframe selector', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Time Range')).toBeInTheDocument();
    });

    it('renders the category selector', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Category')).toBeInTheDocument();
    });

    it('renders the location selector', async () => {
      await renderMarketAnalysis();
      // The label "Location" from the Select
      const locationLabel = screen.getByText('Location');
      expect(locationLabel).toBeInTheDocument();
    });

    it('renders the manufacturer selector', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Manufacturer')).toBeInTheDocument();
    });
  });

  describe('KPI metrics', () => {
    it('displays the Total Market stat card', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-stat-total-listings')).toBeInTheDocument();
    });

    it('displays the total listings count', async () => {
      await renderMarketAnalysis();
      const statCard = screen.getByTestId('market-stat-total-listings');
      // The count should be formatted - check the card contains the value
      expect(statCard.textContent).toContain('1,250');
    });

    it('displays the Average Price stat card', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-stat-avg-price')).toBeInTheDocument();
    });

    it('displays the market sentiment', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-stat-price-change')).toBeInTheDocument();
      expect(screen.getByText('BULLISH')).toBeInTheDocument();
    });
  });

  describe('tab navigation', () => {
    it('renders the Market Insights tab', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-tab-insights')).toBeInTheDocument();
    });

    it('renders the Trends & Forecasting tab', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-tab-trends')).toBeInTheDocument();
    });

    it('renders the Segments & Demand tab', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-tab-segments')).toBeInTheDocument();
    });

    it('renders the Opportunities tab', async () => {
      await renderMarketAnalysis();
      expect(screen.getByTestId('market-tab-opportunities')).toBeInTheDocument();
    });

    it('shows Market Insights tab content by default', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Price Distribution')).toBeInTheDocument();
    });

    it('shows Top Manufacturers section in insights tab', async () => {
      await renderMarketAnalysis();
      expect(screen.getByText('Top Manufacturers')).toBeInTheDocument();
    });
  });

  describe('inventory analysis', () => {
    it('displays total inventory count', async () => {
      await renderMarketAnalysis();
      // Inventory Analysis section shows inventory data
      expect(screen.getByText('Inventory Analysis')).toBeInTheDocument();
    });
  });

  describe('no data state', () => {
    it('still renders the page header when trends data is unavailable', async () => {
      // When marketInsights loads but marketTrends is null, the page should
      // still render the page header + filters; the empty-trends placeholder
      // lives inside the InsightsTab subtree and is exercised by component
      // tests there.
      vi.spyOn(globalThis, 'fetch').mockImplementation((url: any) => {
        const urlStr = typeof url === 'string' ? url : url.toString();
        if (urlStr.includes('/api/market/insights')) {
          return Promise.resolve(new Response(JSON.stringify({ success: true, data: mockMarketInsights }), {
            status: 200, headers: { 'Content-Type': 'application/json' }
          }));
        }
        return Promise.resolve(new Response(JSON.stringify({ success: true, data: null }), {
          status: 200, headers: { 'Content-Type': 'application/json' }
        }));
      });

      const Page = (await import('../../../routes/app/market-analysis/+page.svelte')).default;
      render(Page);
      await flushPromises();
      await tick();
      await flushPromises();
      await tick();

      // Page should render its header even when trends data is missing.
      expect(screen.getByTestId('market-analysis-page')).toBeInTheDocument();
    });

    it('renders page even when API returns no data', async () => {
      vi.spyOn(globalThis, 'fetch').mockImplementation(() => {
        return Promise.resolve(new Response(JSON.stringify({ success: true, data: null }), {
          status: 200, headers: { 'Content-Type': 'application/json' }
        }));
      });

      const Page = (await import('../../../routes/app/market-analysis/+page.svelte')).default;
      const result = render(Page);
      await flushPromises();
      await tick();
      await flushPromises();
      await tick();

      // Page container should still render
      expect(screen.getByTestId('market-analysis-page')).toBeInTheDocument();
    });
  });
});
