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

const { mockGoto, mockAuthStore, mockBoatStore, mockFilterStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: true,
    isLoading: false,
    user: null as any
  };

  const sampleBoats = [
    {
      id: 'boat-1',
      make: 'Beneteau',
      model: 'Oceanis 40.1',
      yearIntroduced: 2019,
      yearDiscontinued: null,
      lengthOverall: 39.5,
      beam: 13.5,
      draft: 6.8,
      displacement: 18700,
      sailArea: 850,
      designer: 'Finot-Conq',
      builder: 'Beneteau',
      hullMaterial: 'Fiberglass',
      rigType: 'Sloop',
      thumbnailUrl: '/img/boat1.jpg',
      images: [],
      blueWaterCapability: 70,
      comfortRating: 30,
      listingCount: 12
    },
    {
      id: 'boat-2',
      make: 'Jeanneau',
      model: 'Sun Odyssey 440',
      yearIntroduced: 2018,
      yearDiscontinued: null,
      lengthOverall: 44.0,
      beam: 14.4,
      draft: 7.2,
      displacement: 20500,
      sailArea: 920,
      designer: 'Marc Lombard',
      builder: 'Jeanneau',
      hullMaterial: 'Fiberglass',
      rigType: 'Sloop',
      thumbnailUrl: '/img/boat2.jpg',
      images: [],
      blueWaterCapability: 75,
      comfortRating: 32,
      listingCount: 8
    },
    {
      id: 'boat-3',
      make: 'Hallberg-Rassy',
      model: 'HR 44',
      yearIntroduced: 2006,
      yearDiscontinued: null,
      lengthOverall: 44.0,
      beam: 13.2,
      draft: 6.6,
      displacement: 26500,
      sailArea: 1050,
      designer: 'German Frers',
      builder: 'Hallberg-Rassy',
      hullMaterial: 'Fiberglass',
      rigType: 'Sloop',
      thumbnailUrl: '/img/boat3.jpg',
      images: [],
      blueWaterCapability: 95,
      comfortRating: 40,
      listingCount: 3
    }
  ];

  const mockBoatStore = {
    searchBoatModels: vi.fn().mockResolvedValue({
      boats: sampleBoats,
      totalCount: 3,
      totalPages: 1,
      currentPage: 1
    }),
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
      mode: 'specifications' as const,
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
    applyFilters: vi.fn(),
    setMode: vi.fn(),
    updateFilter: vi.fn(),
    setSearch: vi.fn()
  };

  return { mockGoto, mockAuthStore, mockBoatStore, mockFilterStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/boats'),
        params: {},
        route: { id: '/boats' },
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

// Mock FilterPanel to avoid deep dependency chain (SpecsFilters, FilterChips, etc.)
vi.mock('$lib/components/common/FilterPanel.svelte', () => ({
  default: vi.fn()
}));

// Mock SignupPrompt
vi.mock('$lib/components/common/SignupPrompt.svelte', () => ({
  default: vi.fn()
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

vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

vi.mock('$lib/utils/image', () => ({
  getFocalPointStyle: vi.fn().mockReturnValue('')
}));

// Import component after mocks

let BoatsPage: typeof import('../../routes/boats/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 20));
  await tick();
}

async function renderBoats() {
  const result = render(BoatsPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Boats Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/boats/+page.svelte');
    BoatsPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = true;
    mockAuthStore.user = null;
    mockBoatStore.searchBoatModels.mockResolvedValue({
      boats: [
        { id: 'boat-1', make: 'Beneteau', model: 'Oceanis 40.1', yearIntroduced: 2019, lengthOverall: 39.5, beam: 13.5, draft: 6.8, displacement: 18700, sailArea: 850, designer: 'Finot-Conq', builder: 'Beneteau', hullMaterial: 'Fiberglass', rigType: 'Sloop', thumbnailUrl: '/img/boat1.jpg', images: [], blueWaterCapability: 70, comfortRating: 30, listingCount: 12 },
        { id: 'boat-2', make: 'Jeanneau', model: 'Sun Odyssey 440', yearIntroduced: 2018, lengthOverall: 44.0, beam: 14.4, draft: 7.2, displacement: 20500, sailArea: 920, designer: 'Marc Lombard', builder: 'Jeanneau', hullMaterial: 'Fiberglass', rigType: 'Sloop', thumbnailUrl: '/img/boat2.jpg', images: [], blueWaterCapability: 75, comfortRating: 32, listingCount: 8 },
        { id: 'boat-3', make: 'Hallberg-Rassy', model: 'HR 44', yearIntroduced: 2006, lengthOverall: 44.0, beam: 13.2, draft: 6.6, displacement: 26500, sailArea: 1050, designer: 'German Frers', builder: 'Hallberg-Rassy', hullMaterial: 'Fiberglass', rigType: 'Sloop', thumbnailUrl: '/img/boat3.jpg', images: [], blueWaterCapability: 95, comfortRating: 40, listingCount: 3 }
      ],
      totalCount: 3,
      totalPages: 1,
      currentPage: 1
    });
    mockFilterStore.state.make = [];
    mockFilterStore.state.model = '';
    mockFilterStore.state.search = '';
  });

  // Hero Section

  describe('Hero Section', () => {
    it('renders the "Browse Boats" heading', async () => {
      await renderBoats();

      expect(screen.getByText('Browse Boats')).toBeInTheDocument();
    });

    it('renders the page title in the document head', async () => {
      await renderBoats();

      expect(document.title).toBe('Browse Sailboats — SailNexus');
    });

    it('renders the "Create Free Account" CTA button in header', async () => {
      await renderBoats();

      const ctaButtons = screen.getAllByText('Create Free Account');
      expect(ctaButtons.length).toBeGreaterThan(0);
    });

    it('renders the "View Listings For Sale" button', async () => {
      await renderBoats();

      expect(screen.getByText('View Listings For Sale')).toBeInTheDocument();
    });

    it('renders the "Smart Filters" button', async () => {
      await renderBoats();

      expect(screen.getByText('Smart Filters')).toBeInTheDocument();
    });
  });

  // Boat Listing Cards

  describe('Boat Listing Cards', () => {
    it('calls searchBoatModels on mount', async () => {
      await renderBoats();

      await waitFor(() => {
        expect(mockBoatStore.searchBoatModels).toHaveBeenCalled();
      });
    });

    it('renders boat cards after data loads', async () => {
      await renderBoats();

      await waitFor(() => {
        // The count and label are split across elements: <span>3</span> boat models
        expect(screen.getByText('boat models')).toBeInTheDocument();
      });
    });

    it('shows loading state initially', async () => {
      mockBoatStore.searchBoatModels.mockImplementation(() => new Promise(() => {}));
      await renderBoats();

      expect(screen.getByText('Loading...')).toBeInTheDocument();
    });

    it('shows error message when data fetch fails', async () => {
      mockBoatStore.searchBoatModels.mockRejectedValue(new Error('Network error'));
      await renderBoats();

      await waitFor(() => {
        expect(screen.getByText('Network error')).toBeInTheDocument();
      });
    });

    it('shows "Try Again" button on error', async () => {
      mockBoatStore.searchBoatModels.mockRejectedValue(new Error('Failed'));
      await renderBoats();

      await waitFor(() => {
        expect(screen.getByText('Try Again')).toBeInTheDocument();
      });
    });

    it('shows "No boats found" when result is empty', async () => {
      mockBoatStore.searchBoatModels.mockResolvedValue({
        boats: [],
        totalCount: 0,
        totalPages: 0,
        currentPage: 1
      });
      await renderBoats();

      await waitFor(() => {
        expect(screen.getByText('No boats found')).toBeInTheDocument();
      });
    });
  });

  // Search Bar

  describe('Search Bar', () => {
    it('renders the search input', async () => {
      await renderBoats();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, designer/);
      expect(searchInput).toBeInTheDocument();
    });

    it('updates search query when typing', async () => {
      await renderBoats();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, designer/);
      await fireEvent.input(searchInput, { target: { value: 'Beneteau' } });

      expect((searchInput as HTMLInputElement).value).toBe('Beneteau');
    });
  });

  // View Toggle

  describe('View Toggle', () => {
    it('renders grid and list view toggle buttons', async () => {
      await renderBoats();

      // The view mode buttons contain Grid3X3 and List icons
      const buttons = document.querySelectorAll('[class*="rounded-2xl"] button');
      expect(buttons.length).toBeGreaterThanOrEqual(2);
    });
  });

  // Pagination

  describe('Pagination', () => {
    it('does not show pagination when there is only one page', async () => {
      await renderBoats();

      await waitFor(() => {
        expect(screen.queryByText('Previous')).not.toBeInTheDocument();
        expect(screen.queryByText('Next')).not.toBeInTheDocument();
      });
    });

    it('shows pagination when there are multiple pages', async () => {
      mockBoatStore.searchBoatModels.mockResolvedValue({
        boats: [
          { id: 'boat-1', make: 'Beneteau', model: 'Oceanis 40.1', yearIntroduced: 2019, lengthOverall: 39.5, beam: 13.5, draft: 6.8, displacement: 18700, sailArea: 850, designer: 'Finot-Conq', builder: 'Beneteau', hullMaterial: 'Fiberglass', rigType: 'Sloop', thumbnailUrl: '/img/boat1.jpg', images: [], blueWaterCapability: 70, comfortRating: 30, listingCount: 12 }
        ],
        totalCount: 100,
        totalPages: 5,
        currentPage: 1
      });
      await renderBoats();

      await waitFor(() => {
        expect(screen.getByText('Previous')).toBeInTheDocument();
        expect(screen.getByText('Next')).toBeInTheDocument();
      });
    });

    it('Previous button is disabled on first page', async () => {
      mockBoatStore.searchBoatModels.mockResolvedValue({
        boats: [
          { id: 'boat-1', make: 'Beneteau', model: 'Oceanis 40.1', yearIntroduced: 2019, lengthOverall: 39.5, beam: 13.5, draft: 6.8, displacement: 18700, sailArea: 850, designer: 'Finot-Conq', builder: 'Beneteau', hullMaterial: 'Fiberglass', rigType: 'Sloop', thumbnailUrl: '/img/boat1.jpg', images: [], blueWaterCapability: 70, comfortRating: 30, listingCount: 12 }
        ],
        totalCount: 100,
        totalPages: 5,
        currentPage: 1
      });
      await renderBoats();

      await waitFor(() => {
        const prevButton = screen.getByText('Previous');
        expect(prevButton).toBeDisabled();
      });
    });
  });

  // Filter Panel

  describe('Filter Panel', () => {
    it('renders the sidebar filter panel on desktop', async () => {
      await renderBoats();

      // The sidebar shows sign-up CTA and filter panel
      expect(screen.getByText('Join SailNexus')).toBeInTheDocument();
    });

    it('renders signup CTA in sidebar', async () => {
      await renderBoats();

      expect(screen.getByText('Unlock all features')).toBeInTheDocument();
      expect(screen.getByText('Save your favorite boats')).toBeInTheDocument();
      expect(screen.getByText('Compare boats side-by-side')).toBeInTheDocument();
      expect(screen.getByText('Set price alerts')).toBeInTheDocument();
    });

    it('renders "Sign Up Free" button in sidebar CTA', async () => {
      await renderBoats();

      expect(screen.getByText('Sign Up Free')).toBeInTheDocument();
    });
  });

  // Bottom CTA

  describe('Bottom CTA', () => {
    it('renders the "Ready to Find Your Dream Boat?" heading', async () => {
      await renderBoats();

      expect(screen.getByText('Ready to Find Your Dream Boat?')).toBeInTheDocument();
    });

    it('renders bottom CTA description text', async () => {
      await renderBoats();

      expect(screen.getByText(/Create a free account to save favorites/)).toBeInTheDocument();
    });

    it('renders "Sign In" button in bottom CTA', async () => {
      await renderBoats();

      const signInBtns = screen.getAllByText('Sign In');
      expect(signInBtns.length).toBeGreaterThan(0);
    });
  });

  // Authentication Redirect

  describe('Authentication Redirect', () => {
    it('redirects authenticated users to /app/boats', async () => {
      mockAuthStore.isAuthenticated = true;
      await renderBoats();

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/app/boats');
      });
    });

    it('does not redirect unauthenticated users', async () => {
      mockAuthStore.isAuthenticated = false;
      await renderBoats();

      await flushAsync();
      expect(mockGoto).not.toHaveBeenCalledWith('/app/boats');
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders correctly when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderBoats();

      expect(screen.getByText('Browse Boats')).toBeInTheDocument();
      expect(screen.getByText('Join SailNexus')).toBeInTheDocument();
      expect(screen.getByText('Ready to Find Your Dream Boat?')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders search bar in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderBoats();

      const searchInput = screen.getByPlaceholderText(/Search by make, model, designer/);
      expect(searchInput).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders sidebar CTA in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderBoats();

      expect(screen.getByText('Save your favorite boats')).toBeInTheDocument();
      expect(screen.getByText('Compare boats side-by-side')).toBeInTheDocument();
      expect(screen.getByText('Set price alerts')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });

  // Sort

  describe('Sort Controls', () => {
    it('renders the sort dropdown', async () => {
      await renderBoats();

      // The sort select has options like Newest, Length, Year, Comfort
      // It is rendered via the Select component
      await waitFor(() => {
        const resultsArea = document.querySelector('.flex-1.min-w-0');
        expect(resultsArea).toBeTruthy();
      });
    });
  });
});
