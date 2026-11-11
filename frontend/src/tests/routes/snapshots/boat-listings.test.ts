import { vi, describe, it, expect, beforeAll } from 'vitest';
import { render } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API (Svelte transitions need it under happy-dom).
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

function stableHtml(container: HTMLElement): string {
  let html = container.innerHTML;
  html = html.replace(/\bs-[A-Za-z0-9_-]{6,}\b/g, 's-HASH');
  html = html.replace(/\bsvelte-[a-z0-9]+\b/g, 'svelte-HASH');
  html = html.replace(/\b(bits|radix|melt)-[A-Za-z0-9_-]{4,}\b/g, '$1-ID');
  html = html.replace(/\b(select|combobox|tooltip|popover|dialog|listbox|menu|tabs|accordion|toast|switch|radio|checkbox)-[A-Za-z0-9_-]{4,}\b/g, '$1-ID');
  html = html.replace(
    /(id|aria-controls|aria-labelledby|aria-describedby|for)="([^"]*?)([0-9a-f]{6,})"/g,
    (_m, attr, prefix) => `${attr}="${prefix}HASH"`
  );
  html = html.replace(/\s*data-svelte-h="[^"]*"/g, '');
  html = html.replace(/\s+/g, ' ').trim();
  return html;
}

const { mockAuthStore, mockBoatStore, mockFilterStore } = vi.hoisted(() => {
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
    }
  ];

  return {
    mockAuthStore: {
      isAuthenticated: false,
      isReady: true,
      isLoading: false,
      user: null as any
    },
    mockBoatStore: {
      boatListings: sampleListings,
      loading: false,
      searchResult: { totalCount: 1, totalPages: 1, currentPage: 1, pageSize: 20 },
      searchBoatListings: vi.fn().mockResolvedValue(undefined),
      updateFilters: vi.fn(),
      comparisonBoats: [] as any[],
      removeFromComparison: vi.fn(),
      clearComparison: vi.fn(),
      favoriteBoats: [] as any[],
      toggleFavorite: vi.fn(),
      loadFavorites: vi.fn().mockResolvedValue(undefined),
      addToComparison: vi.fn()
    },
    mockFilterStore: {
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
    }
  };
});

vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: vi.fn() }));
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
vi.mock('$lib/stores/authStore.svelte', () => ({ authStore: mockAuthStore }));
vi.mock('$lib/stores/boatStore.svelte', () => ({ boatStore: mockBoatStore }));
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
vi.mock('$lib/utils/logger', () => {
  const base = { error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() };
  const scoped = vi.fn(() => base);
  return {
    logger: { ...base, scoped },
    createLogger: vi.fn(() => base)
  };
});
vi.mock('$lib/components/common/FilterPanel.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/common/BoatCard.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/atlas/GlossaryText.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/location/MarketInsightsTooltip.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockResolvedValue({ data: { items: [], totalCount: 1 } }),
    post: vi.fn().mockResolvedValue({ data: null }),
    put: vi.fn().mockResolvedValue({ data: null }),
    delete: vi.fn().mockResolvedValue({ data: null })
  }
}));

let BoatListingsPage: typeof import('../../../routes/boat-listings/+page.svelte').default;

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

describe('Snapshot: /boat-listings', () => {
  beforeAll(async () => {
    const mod = await import('../../../routes/boat-listings/+page.svelte');
    BoatListingsPage = mod.default;
  }, 60000);

  it('renders happy path stably', async () => {
    const { container } = render(BoatListingsPage);
    await flushAsync();
    expect(stableHtml(container)).toMatchSnapshot();
  });
});
