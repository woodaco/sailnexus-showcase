import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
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

// Hoisted mocks

const { mockGoto, mockReplaceState, mockAuthStore, mockBoatStore, mockFilterStore, mockBoatCard } = vi.hoisted(() => {
  const mockGoto = vi.fn();
  const mockReplaceState = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: true,
    isLoading: false,
    user: null as any
  };

  const sampleListings = [
    {
      id: 'listing-1',
      make: 'Beneteau',
      model: 'Oceanis 40.1',
      year: 2020,
      price: 285000,
      currency: 'USD',
      lengthOverall: 39.5,
      location: 'Annapolis, MD',
      city: 'Annapolis',
      state: 'MD',
      country: 'US',
      latitude: 38.97,
      longitude: -76.49,
      condition: 'Used',
      source: 'YachtWorld',
      thumbnailUrl: '/img/listing1.jpg',
      images: [],
      hullMaterial: 'Fiberglass',
      rigType: 'Sloop',
      listingUrl: 'https://example.com/listing1',
      title: '2020 Beneteau Oceanis 40.1'
    },
    {
      id: 'listing-2',
      make: 'Jeanneau',
      model: 'Sun Odyssey 440',
      year: 2019,
      price: 320000,
      currency: 'USD',
      lengthOverall: 44.0,
      location: 'Fort Lauderdale, FL',
      city: 'Fort Lauderdale',
      state: 'FL',
      country: 'US',
      latitude: 26.12,
      longitude: -80.14,
      condition: 'Used',
      source: 'Boat Trader',
      thumbnailUrl: '/img/listing2.jpg',
      images: [],
      hullMaterial: 'Fiberglass',
      rigType: 'Sloop',
      listingUrl: 'https://example.com/listing2',
      title: '2019 Jeanneau Sun Odyssey 440'
    }
  ];

  const mockBoatStore = {
    boatListings: sampleListings,
    loading: false,
    searchResult: {
      totalCount: 2,
      totalPages: 1,
      currentPage: 1,
      pageSize: 20
    },
    searchBoatListings: vi.fn().mockResolvedValue(undefined),
    updateFilters: vi.fn(),
    comparisonBoats: [] as any[],
    removeFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    favoriteBoats: [] as any[],
    toggleFavorite: vi.fn(),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    addToComparison: vi.fn()
  };

  const mockFilterStore = {
    state: {
      mode: 'listings' as const,
      search: '',
      make: [] as string[],
      model: '',
      lengthRange: [20, 80] as [number, number],
      yearRange: [1960, 2026] as [number, number],
      hullMaterial: [] as string[],
      rigType: [] as string[],
      keelType: [] as string[],
      priceRange: [0, 5000000] as [number, number],
      condition: [] as string[],
      sellerType: [] as string[],
      engineHoursRange: [0, 20000] as [number, number],
      engineHPRange: [0, 500] as [number, number],
      dealsOnly: false,
      minDealScore: null,
      recentlyReduced: false,
      hasImages: null,
      daysOnMarket: null,
      sources: [] as string[],
      latitude: null,
      longitude: null,
      maxDistance: null
    },
    activeChips: [] as any[],
    resetFilters: vi.fn(),
    removeFilter: vi.fn(),
    setMode: vi.fn(),
    updateFilter: vi.fn(),
    setSearch: vi.fn(),
    applyFilters: vi.fn()
  };

  const mockBoatCard = vi.fn();

  return { mockGoto, mockReplaceState, mockAuthStore, mockBoatStore, mockFilterStore, mockBoatCard };
});

// Module mocks

vi.mock('$app/navigation', () => ({
  goto: mockGoto,
  replaceState: mockReplaceState
}));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/boat-listings'),
        params: {},
        route: { id: '/boat-listings' },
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
  authStore: mockAuthStore
}));

vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: mockBoatStore
}));

vi.mock('$lib/stores/filterStore.svelte', () => ({
  filterStore: mockFilterStore,
  FILTER_DEFAULTS: {
    priceRange: [0, 5000000],
    yearRange: [1960, 2026],
    lengthRange: [20, 80],
    engineHoursRange: [0, 10000],
    engineHPRange: [0, 500],
    displacementRange: [0, 100000],
    draftRange: [0, 15],
    beamRange: [0, 30],
    fuelCapacityRange: [0, 500],
    waterCapacityRange: [0, 500],
    phrfRange: [0, 300],
    hullSpeedRange: [0, 15],
    capsizeScreeningRange: [0, 3],
    sailAreaRange: [0, 2000],
    saDisplacementRatioRange: [0, 30],
    unitsBuiltRange: [0, 10000]
  }
}));

// Mock FilterPanel to avoid deep dependency chain
vi.mock('$lib/components/common/FilterPanel.svelte', () => ({
  default: vi.fn()
}));

// Mock SignupPrompt
vi.mock('$lib/components/common/SignupPrompt.svelte', () => ({
  default: vi.fn()
}));

// Mock BoatCard to avoid deep component dependencies
vi.mock('$lib/components/common/BoatCard.svelte', () => ({
  default: mockBoatCard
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

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: { plans: [], loading: { plans: false }, errors: { plans: null } }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {}
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() }
}));

// Mock InteractiveMap (Leaflet not available in happy-dom)
vi.mock('$lib/components/map/InteractiveMap.svelte', () => ({
  default: vi.fn()
}));

// Mock TrustIndicators
vi.mock('$lib/components/conversion', () => ({
  TrustIndicators: vi.fn()
}));

// Import component after mocks

let BoatListingsPage: typeof import('../../routes/boat-listings/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 20));
  await tick();
}

async function renderBoatListings() {
  const result = render(BoatListingsPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Boat Listings Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/boat-listings/+page.svelte');
    BoatListingsPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = true;
    mockAuthStore.user = null;
    mockBoatStore.boatListings = [
      { id: 'listing-1', make: 'Beneteau', model: 'Oceanis 40.1', year: 2020, price: 285000, currency: 'USD', lengthOverall: 39.5, location: 'Annapolis, MD', city: 'Annapolis', state: 'MD', country: 'US', latitude: 38.97, longitude: -76.49, condition: 'Used', source: 'YachtWorld', thumbnailUrl: '/img/listing1.jpg', images: [], hullMaterial: 'Fiberglass', rigType: 'Sloop', listingUrl: 'https://example.com/listing1', title: '2020 Beneteau Oceanis 40.1' },
      { id: 'listing-2', make: 'Jeanneau', model: 'Sun Odyssey 440', year: 2019, price: 320000, currency: 'USD', lengthOverall: 44.0, location: 'Fort Lauderdale, FL', city: 'Fort Lauderdale', state: 'FL', country: 'US', latitude: 26.12, longitude: -80.14, condition: 'Used', source: 'Boat Trader', thumbnailUrl: '/img/listing2.jpg', images: [], hullMaterial: 'Fiberglass', rigType: 'Sloop', listingUrl: 'https://example.com/listing2', title: '2019 Jeanneau Sun Odyssey 440' }
    ];
    mockBoatStore.loading = false;
    mockBoatStore.searchResult = {
      totalCount: 2,
      totalPages: 1,
      currentPage: 1,
      pageSize: 20
    };
    mockBoatStore.searchBoatListings.mockResolvedValue(undefined);
  });

  // Hero Section

  describe('Hero Section', () => {
    it('renders the "Boats For Sale" heading', async () => {
      await renderBoatListings();

      expect(screen.getByText('Boats For Sale')).toBeInTheDocument();
    });

    it('sets the page title in document head', async () => {
      await renderBoatListings();

      expect(document.title).toBe('Boats For Sale — SailNexus');
    });

    it('renders "Create Free Account" CTA button in header', async () => {
      await renderBoatListings();

      const ctaButtons = screen.getAllByText('Create Free Account');
      expect(ctaButtons.length).toBeGreaterThan(0);
    });

    it('renders "Browse Models" button', async () => {
      await renderBoatListings();

      expect(screen.getByText('Browse Models')).toBeInTheDocument();
    });

    it('renders "Smart Filters" button', async () => {
      await renderBoatListings();

      expect(screen.getByText('Smart Filters')).toBeInTheDocument();
    });
  });

  // Search Bar

  describe('Search Bar', () => {
    it('renders the search input', async () => {
      await renderBoatListings();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, location/);
      expect(searchInput).toBeInTheDocument();
    });

    it('renders the Search button', async () => {
      await renderBoatListings();

      expect(screen.getByText('Search')).toBeInTheDocument();
    });

    it('updates search query when typing', async () => {
      await renderBoatListings();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, location/);
      await fireEvent.input(searchInput, { target: { value: 'Beneteau' } });

      expect((searchInput as HTMLInputElement).value).toBe('Beneteau');
    });

    it('triggers search on Enter key press', async () => {
      await renderBoatListings();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, location/);
      await fireEvent.input(searchInput, { target: { value: 'test' } });
      await fireEvent.keyPress(searchInput, { key: 'Enter', code: 'Enter', charCode: 13 });

      await waitFor(() => {
        expect(mockBoatStore.searchBoatListings).toHaveBeenCalled();
      });
    });
  });

  // View Mode Toggle

  describe('View Mode Toggle', () => {
    it('renders grid, list, and map view toggle buttons', async () => {
      await renderBoatListings();

      // The view toggle contains three buttons (grid, list, map)
      const viewToggle = document.querySelector('.flex.items-center.gap-1');
      expect(viewToggle).toBeTruthy();
      const buttons = viewToggle?.querySelectorAll('button');
      expect(buttons?.length).toBe(3);
    });
  });

  // Results Display

  describe('Results Display', () => {
    it('shows listings count when results are available', async () => {
      await renderBoatListings();

      await waitFor(() => {
        expect(screen.getByText('2 Listings Found')).toBeInTheDocument();
      });
    });

    it('shows "Search Results" when no search result data', async () => {
      mockBoatStore.searchResult = null as any;
      await renderBoatListings();

      expect(screen.getByText('Search Results')).toBeInTheDocument();
    });

    it('shows sort controls', async () => {
      await renderBoatListings();

      expect(screen.getByText(/Sort by:/)).toBeInTheDocument();
    });

    it('shows loading skeleton when loading', async () => {
      mockBoatStore.loading = true;
      mockBoatStore.boatListings = [];
      await renderBoatListings();

      const pulsingElements = document.querySelectorAll('.animate-pulse');
      expect(pulsingElements.length).toBeGreaterThan(0);
    });

    it('shows empty state when no listings found', async () => {
      mockBoatStore.boatListings = [];
      mockBoatStore.loading = false;
      await renderBoatListings();

      expect(screen.getByText('No Boats Found')).toBeInTheDocument();
    });

    it('shows "Clear All Filters" button in empty state', async () => {
      mockBoatStore.boatListings = [];
      mockBoatStore.loading = false;
      await renderBoatListings();

      expect(screen.getByText('Clear All Filters')).toBeInTheDocument();
    });

    it('shows "Browse Boat Models" button in empty state', async () => {
      mockBoatStore.boatListings = [];
      mockBoatStore.loading = false;
      await renderBoatListings();

      expect(screen.getByText('Browse Boat Models')).toBeInTheDocument();
    });
  });

  // Pagination

  describe('Pagination', () => {
    it('does not show pagination when there is only one page', async () => {
      await renderBoatListings();

      await waitFor(() => {
        // With only 1 page, pagination nav should not appear
        expect(screen.queryByText('Previous')).not.toBeInTheDocument();
      });
    });

    it('shows pagination when there are multiple pages', async () => {
      mockBoatStore.searchResult = {
        totalCount: 100,
        totalPages: 5,
        currentPage: 1,
        pageSize: 20
      };
      await renderBoatListings();

      await waitFor(() => {
        expect(screen.getByText('Previous')).toBeInTheDocument();
        expect(screen.getByText('Next')).toBeInTheDocument();
      });
    });

    it('disables Previous button on first page', async () => {
      mockBoatStore.searchResult = {
        totalCount: 100,
        totalPages: 5,
        currentPage: 1,
        pageSize: 20
      };
      await renderBoatListings();

      await waitFor(() => {
        const prevBtn = screen.getByText('Previous');
        // The Button component wraps text in a div, so get the actual button element
        const buttonEl = prevBtn.closest('button');
        expect(buttonEl).toBeTruthy();
        expect(buttonEl!.disabled).toBe(true);
      });
    });

    it('shows page count information', async () => {
      mockBoatStore.searchResult = {
        totalCount: 100,
        totalPages: 5,
        currentPage: 1,
        pageSize: 20
      };
      await renderBoatListings();

      await waitFor(() => {
        expect(screen.getByText(/Showing page 1 of 5/)).toBeInTheDocument();
      });
    });

    it('Next button issues a search with page=2', async () => {
      mockBoatStore.searchResult = {
        totalCount: 100,
        totalPages: 5,
        currentPage: 1,
        pageSize: 20
      };
      mockBoatStore.searchBoatListings.mockResolvedValue(undefined);
      await renderBoatListings();

      await waitFor(() => {
        expect(screen.getByText('Next')).toBeInTheDocument();
      });

      const nextBtn = screen.getByText('Next').closest('button');
      expect(nextBtn).toBeTruthy();
      await fireEvent.click(nextBtn!);

      await waitFor(() => {
        expect(mockBoatStore.searchBoatListings).toHaveBeenCalledWith(
          expect.objectContaining({ page: 2 })
        );
      });
    });
  });

  // Filter Panel

  describe('Filter Panel', () => {
    it('renders the sidebar with sign-up CTA', async () => {
      await renderBoatListings();

      expect(screen.getByText('Join SailNexus')).toBeInTheDocument();
    });

    it('renders signup CTA benefits', async () => {
      await renderBoatListings();

      expect(screen.getByText('Save your favorite boats')).toBeInTheDocument();
      expect(screen.getByText('Compare boats side-by-side')).toBeInTheDocument();
      expect(screen.getByText('Set price alerts')).toBeInTheDocument();
    });

    it('renders "Sign Up Free" button in sidebar CTA', async () => {
      await renderBoatListings();

      expect(screen.getByText('Sign Up Free')).toBeInTheDocument();
    });
  });

  // Bottom CTA

  describe('Bottom CTA', () => {
    it('renders "Ready to Find Your Dream Boat?" heading', async () => {
      await renderBoatListings();

      expect(screen.getByText('Ready to Find Your Dream Boat?')).toBeInTheDocument();
    });

    it('renders bottom CTA description', async () => {
      await renderBoatListings();

      expect(screen.getByText(/Create a free account to save favorites/)).toBeInTheDocument();
    });

    it('renders Sign In button in bottom CTA', async () => {
      await renderBoatListings();

      const signInBtns = screen.getAllByText('Sign In');
      expect(signInBtns.length).toBeGreaterThan(0);
    });
  });

  // Authentication Redirect

  describe('Authentication Redirect', () => {
    it('redirects authenticated users to /app/boat-listings', async () => {
      mockAuthStore.isAuthenticated = true;
      await renderBoatListings();

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/app/boat-listings');
      });
    });

    it('does not redirect unauthenticated users', async () => {
      mockAuthStore.isAuthenticated = false;
      await renderBoatListings();

      await flushAsync();
      expect(mockGoto).not.toHaveBeenCalledWith('/app/boat-listings');
    });
  });

  // Public Listing Detail Hrefs

  describe('Public listing detail hrefs', () => {
    it('passes /boat-listings/<id> as detailHref to BoatCard on the public page', async () => {
      await renderBoatListings();

      await waitFor(() => {
        expect(mockBoatCard).toHaveBeenCalled();
      });

      // The public page renders two BoatCards (two sample listings)
      expect(mockBoatCard.mock.calls.length).toBe(2);

      // Each call should have detailHref set to /boat-listings/<id>, not /app/boat-listings/<id>
      // Svelte calls components with [this, props] — props are in index 1
      const firstProps = mockBoatCard.mock.calls[0][1] as Record<string, unknown>;
      expect(firstProps.detailHref).toBe('/boat-listings/listing-1');

      const secondProps = mockBoatCard.mock.calls[1][1] as Record<string, unknown>;
      expect(secondProps.detailHref).toBe('/boat-listings/listing-2');
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders page structure in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderBoatListings();

      expect(screen.getByText('Boats For Sale')).toBeInTheDocument();
      expect(screen.getByText('Join SailNexus')).toBeInTheDocument();
      expect(screen.getByText('Ready to Find Your Dream Boat?')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders search bar in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderBoatListings();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, location/);
      expect(searchInput).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders sidebar CTA in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderBoatListings();

      expect(screen.getByText('Save your favorite boats')).toBeInTheDocument();
      expect(screen.getByText('Compare boats side-by-side')).toBeInTheDocument();
      expect(screen.getByText('Set price alerts')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders empty state in dark mode', async () => {
      document.documentElement.classList.add('dark');
      mockBoatStore.boatListings = [];
      mockBoatStore.loading = false;

      await renderBoatListings();

      expect(screen.getByText('No Boats Found')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });
});
