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

let mockUrl = new URL('http://localhost/app/deals');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/deals' },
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

vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: {
    comparisonBoats: [],
    removeFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    favoriteBoats: [],
    toggleFavorite: vi.fn().mockResolvedValue(undefined),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    addToComparison: vi.fn()
  }
}));

const mockSearchBoatListings = vi.fn();
const mockGetDealAnalysis = vi.fn();
const mockGetDealAnalysesBatch = vi.fn();
const mockGetDealScoreThresholds = vi.fn();

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get searchBoatListings() { return mockSearchBoatListings; },
    get getDealAnalysis() { return mockGetDealAnalysis; },
    get getDealAnalysesBatch() { return mockGetDealAnalysesBatch; },
    get getDealScoreThresholds() { return mockGetDealScoreThresholds; }
  }
}));

vi.mock('$lib/config', () => ({
  API_BASE_URL: 'http://localhost:5000/api'
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

const mockListings = [
  { id: 1, year: 2020, make: 'Beneteau', model: 'Oceanis 40', price: 250000, mainImageUrl: 'img1.jpg', lengthOverall: 40, location: 'Annapolis, MD' },
  { id: 2, year: 2019, make: 'Catalina', model: '355', price: 180000, mainImageUrl: null, lengthOverall: 35, location: 'San Diego, CA' }
];

const mockDealAnalysis = {
  dealScore: 85,
  priceVsMarket: -12.5,
  priceChangePercent: -5.2,
  pricePerFoot: 6250,
  hasRecentPriceReduction: true,
  analysis: 'Great deal based on market comparisons'
};

// Helpers

async function renderDeals() {
  mockSearchBoatListings.mockResolvedValue({
    success: true,
    data: { items: mockListings, totalCount: mockListings.length }
  });
  mockGetDealAnalysis.mockResolvedValue({
    success: true,
    data: mockDealAnalysis
  });
  // Page now uses the batch endpoint as its single roundtrip. Mirror
  // the shape of DealAnalysisBatchResponse: items[] keyed by listingId
  // plus a `tierAllowed` flag.
  mockGetDealAnalysesBatch.mockResolvedValue({
    success: true,
    data: {
      tierAllowed: true,
      allowedCount: mockListings.length,
      deniedTierCount: 0,
      notFoundCount: 0,
      items: mockListings.map((l) => ({
        listingId: l.id,
        status: 'Allowed',
        analysis: { ...mockDealAnalysis, boatId: l.id }
      }))
    }
  });
  mockGetDealScoreThresholds.mockResolvedValue({
    success: true,
    data: [
      { value: 0, label: 'Any score' },
      { value: 50, label: '50+ (Any Deal)' },
      { value: 70, label: '70+ (Great Deal)' }
    ]
  });

  const Page = (await import('../../../routes/app/deals/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Render with a server-ordered result set: listings come back in the order the
// API returned them (price ascending), with dealScore in a DIFFERENT order so
// any client-side dealScore re-sort is visible in the rendered card order.
async function renderDealsServerOrdered() {
  const listings = [
    { id: 1, year: 2019, make: 'Beneteau', model: 'Oceanis 38', price: 120000, mainImageUrl: null, lengthOverall: 38, location: 'Annapolis, MD' },
    { id: 2, year: 2018, make: 'Catalina', model: '34', price: 180000, mainImageUrl: null, lengthOverall: 34, location: 'San Diego, CA' },
    { id: 3, year: 2020, make: 'Catalina', model: '340', price: 240000, mainImageUrl: null, lengthOverall: 34, location: 'Boothbay Harbor, ME' }
  ];
  const analyses = [
    { dealScore: 60, priceVsMarket: -5, priceChangePercent: -1, pricePerFoot: 3158, hasRecentPriceReduction: false, analysis: 'Fair value' },
    { dealScore: 95, priceVsMarket: -20, priceChangePercent: -8, pricePerFoot: 5294, hasRecentPriceReduction: true, analysis: 'Strong deal' },
    { dealScore: 75, priceVsMarket: -12, priceChangePercent: -3, pricePerFoot: 7059, hasRecentPriceReduction: false, analysis: 'Good deal' }
  ];
  mockSearchBoatListings.mockResolvedValue({ success: true, data: { items: listings, totalCount: listings.length } });
  mockGetDealAnalysesBatch.mockResolvedValue({
    success: true,
    data: {
      tierAllowed: true,
      allowedCount: listings.length,
      deniedTierCount: 0,
      notFoundCount: 0,
      items: listings.map((l, i) => ({ listingId: l.id, status: 'Allowed', analysis: { ...analyses[i], boatId: l.id } }))
    }
  });
  mockGetDealScoreThresholds.mockResolvedValue({ success: true, data: [{ value: 0, label: 'Any score' }] });

  const Page = (await import('../../../routes/app/deals/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

async function renderDealsEmpty() {
  mockSearchBoatListings.mockResolvedValue({
    success: true,
    data: { items: [], totalCount: 0 }
  });
  mockGetDealAnalysesBatch.mockResolvedValue({
    success: true,
    data: {
      tierAllowed: true,
      allowedCount: 0,
      deniedTierCount: 0,
      notFoundCount: 0,
      items: []
    }
  });
  mockGetDealScoreThresholds.mockResolvedValue({
    success: true,
    data: [
      { value: 0, label: 'Any score' },
      { value: 50, label: '50+ (Any Deal)' }
    ]
  });

  const Page = (await import('../../../routes/app/deals/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

async function renderDealsError() {
  mockSearchBoatListings.mockRejectedValue(new Error('Failed to load deals'));
  mockGetDealScoreThresholds.mockResolvedValue({ success: true, data: [] });

  const Page = (await import('../../../routes/app/deals/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// The Sort By select renders inside the collapsible Filters panel, so it is
// not in the document until the toggle is clicked. Open the panel, then return
// the sort combobox. The Select's <label> is a sibling (not name-linked to the
// role=combobox element), so identify it by its rendered value text rather
// than an accessible name.
async function openFiltersAndFindSortBox() {
  await fireEvent.click(screen.getByTestId('deals-filters-toggle'));
  await tick();
  await flushPromises();
  const sortBox = screen
    .getAllByRole('combobox')
    .find((el) => /best deals first/i.test(el.textContent ?? ''));
  if (!sortBox) {
    throw new Error('Sort By combobox not found after opening filters panel');
  }
  return sortBox;
}

// Tests

describe('Deals Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.restoreAllMocks();
    mockUrl = new URL('http://localhost/app/deals');
  });

  describe('rendering', () => {
    it('renders the deals page container', { timeout: 30000 }, async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-page')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderDeals();
      await waitFor(() => {
        expect(document.title).toBe('Find Deals — SailNexus');
      });
    });

    it('displays the Deal Finder heading', async () => {
      await renderDeals();
      expect(screen.getByText('Deal Finder')).toBeInTheDocument();
    });

    it('displays the page description', async () => {
      await renderDeals();
      expect(screen.getByText(/best sailboat deals/i)).toBeInTheDocument();
    });
  });

  describe('controls', () => {
    it('renders the Filters toggle button', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-filters-toggle')).toBeInTheDocument();
    });

    it('renders the Refresh button', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-refresh')).toBeInTheDocument();
    });
  });

  describe('data loading', () => {
    it('fetches listings on mount', async () => {
      await renderDeals();
      expect(mockSearchBoatListings).toHaveBeenCalled();
    });

    it('fetches deal analyses via a single batch call (no N+1)', async () => {
      await renderDeals();
      expect(mockGetDealAnalysesBatch).toHaveBeenCalledTimes(1);
      expect(mockGetDealAnalysesBatch).toHaveBeenCalledWith(
        mockListings.map((l) => l.id)
      );
    });
  });

  describe('deal cards', () => {
    it('renders deal cards when deals are loaded', async () => {
      await renderDeals();
      const cards = screen.getAllByTestId('deal-card');
      expect(cards.length).toBe(2);
    });

    it('displays boat titles on deal cards', async () => {
      await renderDeals();
      expect(screen.getByText('2020 Beneteau Oceanis 40')).toBeInTheDocument();
      expect(screen.getByText('2019 Catalina 355')).toBeInTheDocument();
    });

    it('displays deal score badges', async () => {
      await renderDeals();
      const badges = screen.getAllByTestId('deal-score-badge');
      expect(badges.length).toBe(2);
    });

    it('displays AI insights when available', async () => {
      await renderDeals();
      const insights = screen.getAllByTestId('deal-ai-insight');
      expect(insights.length).toBeGreaterThan(0);
    });

    it('renders View Details buttons for each deal', async () => {
      await renderDeals();
      const viewButtons = screen.getAllByTestId('deal-view-details');
      expect(viewButtons.length).toBe(2);
    });

    it('renders favorite buttons for each deal', async () => {
      await renderDeals();
      const favButtons = screen.getAllByTestId('deal-add-favorite');
      expect(favButtons.length).toBe(2);
    });
  });

  describe('stats bar', () => {
    it('displays the Total Deals stat', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-stat-total')).toBeInTheDocument();
    });

    it('displays the Amazing Deals stat', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-stat-amazing')).toBeInTheDocument();
    });

    it('displays the Price Drops stat', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-stat-drops')).toBeInTheDocument();
    });

    it('displays the Avg Score stat', async () => {
      await renderDeals();
      expect(screen.getByTestId('deals-stat-avg-score')).toBeInTheDocument();
    });
  });

  describe('empty state', () => {
    it('shows empty state when no deals are found', async () => {
      await renderDealsEmpty();
      expect(screen.getByTestId('deals-empty-state')).toBeInTheDocument();
    });

    it('displays helpful message in empty state', async () => {
      await renderDealsEmpty();
      expect(screen.getByText('No Deals Found')).toBeInTheDocument();
    });
  });

  describe('error state', () => {
    it('shows error message when fetch fails', async () => {
      await renderDealsError();
      expect(screen.getByText('Unable to Load Deals')).toBeInTheDocument();
    });

    it('displays a Try Again button on error', async () => {
      await renderDealsError();
      expect(screen.getByText('Try Again')).toBeInTheDocument();
    });
  });

  describe('interactions', () => {
    it('toggles filter panel visibility when filter button is clicked', async () => {
      await renderDeals();
      // Initially the filter panel should not be visible
      expect(screen.queryByTestId('deals-filters-panel')).not.toBeInTheDocument();

      // Click the filter toggle
      const filterToggle = screen.getByTestId('deals-filters-toggle');
      await fireEvent.click(filterToggle);
      await tick();
      await flushPromises();

      expect(screen.getByTestId('deals-filters-panel')).toBeInTheDocument();
    });

    it('navigates to boat details when View Details is clicked', async () => {
      const { goto } = await import('$app/navigation');
      await renderDeals();
      const viewButtons = screen.getAllByTestId('deal-view-details');
      await fireEvent.click(viewButtons[0]);
      await tick();
      expect(goto).toHaveBeenCalledWith('/app/boat-listings/1');
    });

    it('calls toggleFavorite when favorite button is clicked', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      await renderDeals();
      const favButtons = screen.getAllByTestId('deal-add-favorite');
      await fireEvent.click(favButtons[0]);
      await tick();
      expect(boatStore.toggleFavorite).toHaveBeenCalledWith(1);
    });
  });

  describe('sort behavior (FIND-006)', () => {
    it('sends sortDirection asc when "Price: Low to High" is applied', async () => {
      await renderDealsServerOrdered();
      await screen.findByTestId('deals-page');

      // The Sort By select lives inside the collapsible Filters panel.
      const sortBox = await openFiltersAndFindSortBox();
      await fireEvent.click(sortBox);
      await tick();
      await flushPromises();

      // Choose "Price: Low to High" and apply the filters.
      await fireEvent.click(screen.getByRole('option', { name: /price: low to high/i }));
      await tick();
      await flushPromises();
      await fireEvent.click(screen.getByTestId('deals-apply-filters'));
      await waitFor(() =>
        expect(mockSearchBoatListings).toHaveBeenLastCalledWith(
          expect.objectContaining({ sortBy: 'price', sortDirection: 'asc' })
        )
      );
    });

    it('sends sortDirection desc when "Best Deals First" is applied', async () => {
      await renderDealsServerOrdered();
      await screen.findByTestId('deals-page');

      const sortBox = await openFiltersAndFindSortBox();
      await fireEvent.click(sortBox);
      await tick();
      await flushPromises();
      await fireEvent.click(screen.getByRole('option', { name: /best deals first/i }));
      await tick();
      await flushPromises();
      await fireEvent.click(screen.getByTestId('deals-apply-filters'));
      await waitFor(() =>
        expect(mockSearchBoatListings).toHaveBeenLastCalledWith(
          expect.objectContaining({ sortBy: 'dealScore', sortDirection: 'desc' })
        )
      );
    });

    it('preserves the server order — no client-side dealScore re-sort', async () => {
      await renderDealsServerOrdered();
      await waitFor(() =>
        expect(screen.getAllByTestId('deal-card').length).toBe(3)
      );

      // Server returned id 1, 2, 3 (price asc) but dealScores are 60, 95, 75.
      // A client-side dealScore-desc re-sort would render 2, 3, 1 — so the
      // rendered card order must be exactly the server order to pass.
      const cards = screen.getAllByTestId('deal-card');
      expect(cards).toHaveLength(3);
      expect(cards[0].textContent).toContain('2019 Beneteau Oceanis 38');
      expect(cards[1].textContent).toContain('2018 Catalina 34');
      expect(cards[2].textContent).toContain('2020 Catalina 340');
    });
  });
});
