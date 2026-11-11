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

let mockUrl = new URL('http://localhost/app/boats');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/boats' },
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

// Mock boat store
const mockBoats = [
  {
    id: 1,
    make: 'Beneteau',
    model: 'Oceanis 40',
    yearIntroduced: 2018,
    lengthOverall: 40,
    designer: 'Finot-Conq',
    builder: 'Beneteau',
    category: 'Cruiser',
    hullTypeDetailed: 'Monohull',
    riggingTypeDetailed: 'Sloop',
    comfortRatio: 35,
    hullMaterial: 'Fiberglass',
    keelType: 'Fin',
    isActive: true,
    listingCount: 5,
    createdDate: '2024-01-01T00:00:00Z'
  },
  {
    id: 2,
    make: 'Jeanneau',
    model: 'Sun Odyssey 449',
    yearIntroduced: 2017,
    lengthOverall: 44,
    designer: 'Philippe Briand',
    builder: 'Jeanneau',
    category: 'Cruiser',
    hullTypeDetailed: 'Monohull',
    riggingTypeDetailed: 'Sloop',
    comfortRatio: 38,
    hullMaterial: 'Fiberglass',
    keelType: 'Fin',
    isActive: true,
    listingCount: 3,
    createdDate: '2024-01-02T00:00:00Z'
  },
  {
    id: 3,
    make: 'Catalina',
    model: '355',
    yearIntroduced: 2015,
    lengthOverall: 35,
    designer: 'Gerry Douglas',
    builder: 'Catalina',
    category: 'Cruiser',
    hullTypeDetailed: 'Monohull',
    riggingTypeDetailed: 'Sloop',
    comfortRatio: 30,
    hullMaterial: 'Fiberglass',
    keelType: 'Fin',
    isActive: true,
    listingCount: 8,
    createdDate: '2024-01-03T00:00:00Z'
  }
];

vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: {
    comparisonBoats: [],
    removeFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    favoriteBoats: [],
    favoriteBoatModels: [],
    toggleFavorite: vi.fn(),
    toggleBoatModelFavorite: vi.fn(),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    loadFavoriteBoatModels: vi.fn().mockResolvedValue([]),
    addToComparison: vi.fn(),
    searchBoatModels: vi.fn().mockResolvedValue({
      boats: mockBoats,
      totalCount: 3,
      totalPages: 1,
      currentPage: 1
    })
  }
}));

vi.mock('$lib/stores/appStore.svelte', () => ({
  appStore: {
    get darkMode() { return false; }
  }
}));

vi.mock('$lib/stores/filterStore.svelte', () => ({
  filterStore: {
    state: {
      search: '',
      make: [],
      model: '',
      lengthRange: [20, 80],
      yearRange: [1960, 2026],
      hullType: [],
      rigType: [],
      designer: [],
      builder: [],
      category: [],
      blueWater: false,
      hullMaterial: [],
      keelType: [],
      sortBy: 'name'
    },
    get filterCount() { return 0; },
    setFilter: vi.fn(),
    setFilters: vi.fn(),
    resetFilters: vi.fn(),
    initFromUrl: vi.fn(),
    syncToUrl: vi.fn()
  }
}));

// Mock apiService
const mockApiServiceGet = vi.fn().mockResolvedValue({
  success: true,
  data: { makes: [], models: [], yearRange: { min: 1970, max: 2030 }, lengthRange: { min: 0, max: 100 }, priceRange: { min: 0, max: 1000000 } }
});

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    searchListingsByMakeModel: vi.fn().mockResolvedValue({
      success: true,
      data: { items: [], totalCount: 0 }
    }),
    get: mockApiServiceGet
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

// Mock bits-ui based UI components (they don't work in happy-dom)
// Svelte 5 compiled components are called as: Component($$anchor, $$props)
// where $$props.children is a snippet function: ($$anchor) => void
// We create real DOM elements that spread HTML-compatible props and render children.
import * as $ from 'svelte/internal/client';

const makeSvelte5Component = (tagName = 'div') => {
  const fn = function ($$anchor: any, $$props?: any) {
    // Create a real DOM wrapper element so HTML attributes (data-testid, placeholder, class, etc.) are rendered
    const el = document.createElement(tagName);

    // Spread HTML-compatible props onto the element
    if ($$props) {
      for (const [key, value] of Object.entries($$props)) {
        if (key === 'children' || key === '$$slots' || key === '$$events' || key === '$$legacy'
            || key === 'child' || key === 'ref' || typeof value === 'function') continue;
        if (typeof value === 'string' || typeof value === 'number' || typeof value === 'boolean') {
          el.setAttribute(key, String(value));
        }
      }
    }

    // Append the element to the anchor's parent (where Svelte inserts content)
    if ($$anchor?.parentNode) {
      $$anchor.parentNode.insertBefore(el, $$anchor);
    }

    // Render children (slot content) inside this element
    if ($$props?.children && typeof $$props.children === 'function') {
      try {
        // Create an anchor comment for children to mount onto
        const childAnchor = document.createComment('');
        el.appendChild(childAnchor);
        $$props.children(childAnchor);
      } catch (_) {
        // Silently ignore render errors in mocked components
      }
    }
  } as any;
  fn.$$render = (_r: any, _p: any, _b: any, slots: any) => `<${tagName}>${slots?.default?.() || ''}</${tagName}>`;
  fn.render = () => ({ html: `<${tagName}></${tagName}>`, head: '' });
  return fn;
};

const makeInputComponent = () => makeSvelte5Component('input');
const makeButtonComponent = () => makeSvelte5Component('button');
const makeSelectComponent = () => makeSvelte5Component('select');

vi.mock('$lib/components/ui/tooltip', () => ({
  Root: makeSvelte5Component(),
  Trigger: makeSvelte5Component(),
  Content: makeSvelte5Component(),
  Provider: makeSvelte5Component(),
  Portal: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/card', () => ({
  Root: makeSvelte5Component(),
  Header: makeSvelte5Component(),
  Title: makeSvelte5Component(),
  Description: makeSvelte5Component(),
  Content: makeSvelte5Component(),
  Footer: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/dialog', () => ({
  Root: makeSvelte5Component(),
  Trigger: makeSvelte5Component(),
  Content: makeSvelte5Component(),
  Header: makeSvelte5Component(),
  Title: makeSvelte5Component(),
  Description: makeSvelte5Component(),
  Footer: makeSvelte5Component(),
  Close: makeSvelte5Component(),
  Portal: makeSvelte5Component(),
  Overlay: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/select', () => ({
  Root: makeSvelte5Component(),
  Trigger: makeButtonComponent(),
  Value: makeSvelte5Component('span'),
  Content: makeSvelte5Component(),
  Item: makeSvelte5Component(),
  Group: makeSvelte5Component(),
  Label: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/tabs', () => ({
  Root: makeSvelte5Component(),
  List: makeSvelte5Component(),
  Trigger: makeSvelte5Component(),
  Content: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/button', () => ({
  Root: makeButtonComponent()
}));

vi.mock('$lib/components/ui/input', () => ({
  Root: makeInputComponent()
}));

vi.mock('$lib/components/ui/slider', () => ({
  Root: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/checkbox', () => ({
  Root: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/carousel', () => ({
  Root: makeSvelte5Component(),
  Content: makeSvelte5Component(),
  Item: makeSvelte5Component(),
  Previous: makeSvelte5Component(),
  Next: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/accordion', () => ({
  Root: makeSvelte5Component(),
  Item: makeSvelte5Component(),
  Trigger: makeSvelte5Component(),
  Content: makeSvelte5Component()
}));

vi.mock('$lib/components/ui/badge/badge.svelte', () => ({
  default: makeSvelte5Component()
}));

// Mock child components that are complex (Svelte 5 components must be functions)
vi.mock('$lib/components/common/FilterPanel.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/common/SaveSearchModal.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/common/SavedSearchesSidebar.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/boats/BoatModelCard.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/boats/ListingsDrawer.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/boats/ComparisonMatrix.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/BoatDetails.svelte', () => ({
  default: makeSvelte5Component()
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: makeSvelte5Component()
}));

// Mock global fetch for filter options
const mockFetch = vi.fn().mockResolvedValue({
  ok: true,
  json: vi.fn().mockResolvedValue({
    makes: ['Beneteau', 'Jeanneau', 'Catalina'],
    categories: ['Cruiser', 'Racer'],
    hullTypes: ['Monohull', 'Catamaran'],
    rigTypes: ['Sloop', 'Cutter'],
    designers: [],
    builders: []
  })
});
vi.stubGlobal('fetch', mockFetch);

// Helpers

async function renderBoats() {
  const Page = (await import('../../../routes/app/boats/+page.svelte')).default;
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

describe('Boats Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/boats');

    // Re-set mock return values after clearAllMocks
    const { boatStore } = await import('$lib/stores/boatStore.svelte');
    vi.mocked(boatStore.searchBoatModels).mockResolvedValue({
      boats: mockBoats,
      totalCount: 3,
      totalPages: 1,
      currentPage: 1
    });
    vi.mocked(boatStore.loadFavoriteBoatModels).mockResolvedValue([]);

    mockFetch.mockResolvedValue({
      ok: true,
      json: vi.fn().mockResolvedValue({
        makes: ['Beneteau', 'Jeanneau', 'Catalina'],
        categories: ['Cruiser', 'Racer'],
        hullTypes: ['Monohull', 'Catamaran'],
        rigTypes: ['Sloop', 'Cutter'],
        designers: [],
        builders: []
      })
    });
  });

  // Rendering

  describe('rendering', () => {
    it('renders the boats page with title', { timeout: 30000 }, async () => {
      await renderBoats();
      expect(screen.getByText('Boat Models')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderBoats();
      await waitFor(() => {
        expect(document.title).toBe('Boat Models — SailNexus');
      });
    });

    it('renders the search input', async () => {
      await renderBoats();
      const searchInput = screen.getByPlaceholderText(/search by make, model/i);
      expect(searchInput).toBeInTheDocument();
    });

    it('renders the view mode toggle buttons', async () => {
      await renderBoats();
      expect(screen.getByTestId('grid-view-button')).toBeInTheDocument();
      expect(screen.getByTestId('list-view-button')).toBeInTheDocument();
    });

    it('renders the sort dropdown', async () => {
      await renderBoats();
      expect(screen.getByTestId('sort-dropdown')).toBeInTheDocument();
    });

    it('renders the save search button', async () => {
      await renderBoats();
      expect(screen.getByTestId('save-search-btn')).toBeInTheDocument();
    });

    it('displays action buttons (Compare, Filters)', async () => {
      await renderBoats();
      // The header labels were updated: "Compare Models" instead of
      // "Compare Listings" (boats page now targets boat models).
      expect(screen.getByText('Compare Models')).toBeInTheDocument();
      expect(screen.getByText('Smart Filters')).toBeInTheDocument();
    });
  });

  // Data Loading

  describe('data loading', () => {
    it('calls searchBoatModels on mount', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      await renderBoats();
      expect(boatStore.searchBoatModels).toHaveBeenCalled();
    });

    it('calls loadFavoriteBoatModels on mount', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      await renderBoats();
      expect(boatStore.loadFavoriteBoatModels).toHaveBeenCalled();
    });

    it('fetches filter options on mount', async () => {
      await renderBoats();
      expect(mockApiServiceGet).toHaveBeenCalledWith('/api/boats/filter-options');
    });

    it('displays results count after loading', async () => {
      await renderBoats();
      const resultsCount = screen.getByTestId('results-count');
      expect(resultsCount).toBeInTheDocument();
      expect(resultsCount).toHaveTextContent('boat models found');
    });
  });

  // Empty State

  describe('empty state', () => {
    it('shows "No boats found" when no results', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      vi.mocked(boatStore.searchBoatModels).mockResolvedValueOnce({
        boats: [],
        totalCount: 0,
        totalPages: 0,
        currentPage: 1
      });

      await renderBoats();
      expect(screen.getByTestId('no-results')).toHaveTextContent('No boats found');
    });
  });

  // Loading State

  describe('loading state', () => {
    it('shows loading skeletons while data is being fetched', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      // Create a promise that never resolves to keep loading state
      vi.mocked(boatStore.searchBoatModels).mockReturnValue(new Promise(() => {}));

      const Page = (await import('../../../routes/app/boats/+page.svelte')).default;
      render(Page);
      // Don't flush so loading stays true
      await tick();

      expect(screen.getByText('Loading boat models...')).toBeInTheDocument();
    });
  });

  // View Toggle

  describe('view toggle', () => {
    it('renders grid view button', async () => {
      await renderBoats();
      const gridBtn = screen.getByTestId('grid-view-button');
      expect(gridBtn).toBeInTheDocument();
      expect(gridBtn).toHaveTextContent('Grid');
    });

    it('renders list view button', async () => {
      await renderBoats();
      const listBtn = screen.getByTestId('list-view-button');
      expect(listBtn).toBeInTheDocument();
      expect(listBtn).toHaveTextContent('List');
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('has dark mode classes on the page container', async () => {
      await renderBoats();
      const container = document.querySelector('.dark\\:from-slate-900');
      expect(container).toBeInTheDocument();
    });
  });
});
