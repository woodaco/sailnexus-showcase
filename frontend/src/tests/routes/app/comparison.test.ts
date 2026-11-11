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

let mockUrl = new URL('http://localhost/app/comparison');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/comparison' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Boat store mock with comparison boats
let _comparisonBoats: any[] = [];
let _comparisonBoatModels: any[] = [];

vi.mock('$lib/stores/boatStore.svelte', () => ({
  boatStore: {
    get comparisonBoats() { return _comparisonBoats; },
    get comparisonBoatModels() { return _comparisonBoatModels; },
    removeFromComparison: vi.fn(),
    removeBoatModelFromComparison: vi.fn(),
    clearComparison: vi.fn(),
    clearBoatModelComparison: vi.fn(),
    get favoriteBoats() { return []; },
    get favoriteBoatModels() { return []; },
    toggleFavorite: vi.fn(),
    toggleBoatModelFavorite: vi.fn(),
    loadFavorites: vi.fn().mockResolvedValue(undefined),
    loadFavoriteBoatModels: vi.fn().mockResolvedValue(undefined),
    addToComparison: vi.fn(),
    addBoatModelToComparison: vi.fn()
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

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    isPro: false,
    isEnterprise: false,
    isSubscribed: false,
    fetchStatus: vi.fn().mockResolvedValue(undefined)
  }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    compareListings: vi.fn().mockResolvedValue({
      success: true,
      data: { Listings: [] }
    }),
    getSemanticSimilarity: vi.fn().mockResolvedValue({
      success: true,
      data: { score: 0.85, interpretation: 'Very similar boats' }
    })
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

// Mock pageEntrance action
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Test Data

function createBoat(id: number, overrides: Record<string, any> = {}) {
  return {
    id,
    title: `2020 Test Boat ${id}`,
    make: 'Beneteau',
    model: `Oceanis ${30 + id}`,
    year: 2020,
    price: 100000 + id * 10000,
    lengthOverall: 35 + id,
    beam: 12,
    draft: 6,
    displacement: 15000,
    ballast: 5000,
    sailArea: 800,
    hullMaterial: 'Fiberglass',
    rigType: 'Sloop',
    engineHP: 40,
    fuelCapacity: 50,
    waterCapacity: 100,
    berths: 6,
    city: 'Annapolis',
    state: 'MD',
    country: 'US',
    location: 'Annapolis, MD',
    mainImageUrl: `https://example.com/boat${id}.jpg`,
    images: [],
    features: ['GPS', 'Autopilot'],
    source: 'YachtWorld',
    sourceUrl: `https://yachtworld.com/boat/${id}`,
    condition: 'Used',
    engineHours: 500,
    daysOnMarket: 30,
    blueWaterRating: { overallScore: 7.5, seaworthiness: 8, comfort: 7, handling: 7 },
    dealScore: 85,
    equipment: 'GPS, Autopilot, Radar',
    ...overrides
  };
}

// Helpers

async function renderComparison() {
  const Page = (await import('../../../routes/app/comparison/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Comparison Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    _comparisonBoats = [];
    mockUrl = new URL('http://localhost/app/comparison');

    // Re-set mock return values after clearAllMocks wipes them
    const { boatStore } = await import('$lib/stores/boatStore.svelte');
    vi.mocked(boatStore.loadFavorites).mockResolvedValue(undefined as any);

    const { apiService } = await import('$lib/services/apiService');
    vi.mocked(apiService.compareListings).mockResolvedValue({
      success: true,
      data: { Listings: [] }
    } as any);
    vi.mocked(apiService.getSemanticSimilarity).mockResolvedValue({
      success: true,
      data: { score: 0.85, interpretation: 'Very similar boats' }
    } as any);

    const { subscriptionStore } = await import('$lib/stores/subscriptionStore.svelte');
    vi.mocked(subscriptionStore.fetchStatus).mockResolvedValue(undefined as any);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the comparison page container', { timeout: 30000 }, async () => {
      await renderComparison();
      expect(screen.getByTestId('comparison-page')).toBeInTheDocument();
    });

    it('displays the page title', async () => {
      await renderComparison();
      expect(screen.getByTestId('page-title')).toHaveTextContent('Compare');
    });
  });

  // Empty State

  describe('empty state', () => {
    it('shows empty state when no boats are in comparison', async () => {
      _comparisonBoats = [];
      await renderComparison();
      expect(screen.getByTestId('comparison-empty-state')).toBeInTheDocument();
    });

    it('does not show add-comparison-btn in empty state (shown only with 1-2 boats)', async () => {
      _comparisonBoats = [];
      await renderComparison();
      // The add-comparison-btn only renders when 1 or 2 boats are present (< 3 slots),
      // not in the empty state which shows a "Find Boats to Compare" button instead.
      expect(screen.queryByTestId('add-comparison-btn')).not.toBeInTheDocument();
    });

    it('shows add comparison button when 1 boat is present', async () => {
      _comparisonBoats = [createBoat(1)];
      await renderComparison();
      expect(screen.getByTestId('add-comparison-btn')).toBeInTheDocument();
    });
  });

  // With Boats

  describe('with comparison boats', () => {
    it('renders boat cards when boats are present', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const boats = screen.getAllByTestId('comparison-boat');
      expect(boats.length).toBe(2);
    });

    it('displays boat titles', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const titles = screen.getAllByTestId('boat-title');
      expect(titles.length).toBe(2);
    });

    it('displays boat prices', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const prices = screen.getAllByTestId('boat-price');
      expect(prices.length).toBe(2);
    });

    it('shows remove buttons for each boat', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const removeButtons = screen.getAllByTestId('remove-comparison-btn');
      expect(removeButtons.length).toBe(2);
    });

    it('shows view details buttons for each boat', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const viewButtons = screen.getAllByTestId('view-details');
      expect(viewButtons.length).toBe(2);
    });

    it('shows favorite buttons for each boat', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      const favButtons = screen.getAllByTestId('favorite-button');
      expect(favButtons.length).toBe(2);
    });

    it('shows clear all button when boats are present', async () => {
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();
      expect(screen.getByTestId('clear-all-btn')).toBeInTheDocument();
    });

    it('calls loadFavorites on mount', async () => {
      const { boatStore } = await import('$lib/stores/boatStore.svelte');
      _comparisonBoats = [createBoat(1)];
      await renderComparison();
      expect(boatStore.loadFavorites).toHaveBeenCalled();
    });
  });

  // Comparison Table

  describe('comparison table', () => {
    it('renders the comparison table when compareListings returns data', async () => {
      const { apiService } = await import('$lib/services/apiService');
      const boat1 = createBoat(1);
      const boat2 = createBoat(2);
      vi.mocked(apiService.compareListings).mockResolvedValue({
        success: true,
        data: {
          Listings: [
            { id: boat1.id, title: boat1.title, make: boat1.make, model: boat1.model, year: boat1.year, price: boat1.price, lengthOverall: boat1.lengthOverall, beam: boat1.beam, draft: boat1.draft, hullMaterial: boat1.hullMaterial, rigType: boat1.rigType, engineHP: boat1.engineHP, fuelCapacity: boat1.fuelCapacity, waterCapacity: boat1.waterCapacity, berths: boat1.berths, city: boat1.city, state: boat1.state, country: boat1.country, mainImageUrl: boat1.mainImageUrl, images: [], equipment: boat1.equipment, source: boat1.source, sourceUrl: boat1.sourceUrl, condition: boat1.condition, engineHours: boat1.engineHours, daysOnMarket: boat1.daysOnMarket, dealScore: boat1.dealScore, displacement: boat1.displacement, ballast: boat1.ballast, sailArea: boat1.sailArea, blueWaterRating: 7.5, pricePerFoot: 3000, estimatedTravelCost: 0, totalCostWithTravel: 0 },
            { id: boat2.id, title: boat2.title, make: boat2.make, model: boat2.model, year: boat2.year, price: boat2.price, lengthOverall: boat2.lengthOverall, beam: boat2.beam, draft: boat2.draft, hullMaterial: boat2.hullMaterial, rigType: boat2.rigType, engineHP: boat2.engineHP, fuelCapacity: boat2.fuelCapacity, waterCapacity: boat2.waterCapacity, berths: boat2.berths, city: boat2.city, state: boat2.state, country: boat2.country, mainImageUrl: boat2.mainImageUrl, images: [], equipment: boat2.equipment, source: boat2.source, sourceUrl: boat2.sourceUrl, condition: boat2.condition, engineHours: boat2.engineHours, daysOnMarket: boat2.daysOnMarket, dealScore: boat2.dealScore, displacement: boat2.displacement, ballast: boat2.ballast, sailArea: boat2.sailArea, blueWaterRating: 7.5, pricePerFoot: 3000, estimatedTravelCost: 0, totalCostWithTravel: 0 }
          ]
        }
      } as any);

      _comparisonBoats = [boat1, boat2];
      await renderComparison();
      await flushPromises();
      await tick();
      await flushPromises();
      await tick();

      expect(screen.getByTestId('comparison-table')).toBeInTheDocument();
    });

    it('shows category headers in the table when analysis is loaded', async () => {
      const { apiService } = await import('$lib/services/apiService');
      const boat1 = createBoat(1);
      const boat2 = createBoat(2);
      vi.mocked(apiService.compareListings).mockResolvedValue({
        success: true,
        data: {
          Listings: [
            { id: boat1.id, title: boat1.title, make: boat1.make, model: boat1.model, year: boat1.year, price: boat1.price, lengthOverall: boat1.lengthOverall, beam: boat1.beam, draft: boat1.draft, hullMaterial: 'Fiberglass', rigType: 'Sloop', engineHP: 40, fuelCapacity: 50, waterCapacity: 100, berths: 6, city: 'A', state: 'MD', country: 'US', mainImageUrl: '', images: [], equipment: '', source: '', sourceUrl: '', condition: '', engineHours: 0, daysOnMarket: 0, dealScore: 0, displacement: 0, ballast: 0, sailArea: 0, blueWaterRating: 0, pricePerFoot: 0, estimatedTravelCost: 0, totalCostWithTravel: 0 },
            { id: boat2.id, title: boat2.title, make: boat2.make, model: boat2.model, year: boat2.year, price: boat2.price, lengthOverall: boat2.lengthOverall, beam: boat2.beam, draft: boat2.draft, hullMaterial: 'Fiberglass', rigType: 'Sloop', engineHP: 40, fuelCapacity: 50, waterCapacity: 100, berths: 6, city: 'A', state: 'MD', country: 'US', mainImageUrl: '', images: [], equipment: '', source: '', sourceUrl: '', condition: '', engineHours: 0, daysOnMarket: 0, dealScore: 0, displacement: 0, ballast: 0, sailArea: 0, blueWaterRating: 0, pricePerFoot: 0, estimatedTravelCost: 0, totalCostWithTravel: 0 }
          ]
        }
      } as any);

      _comparisonBoats = [boat1, boat2];
      await renderComparison();
      await flushPromises();
      await tick();
      await flushPromises();
      await tick();

      const headers = screen.getAllByTestId('category-header');
      expect(headers.length).toBeGreaterThan(0);
    });
  });

  // Semantic Similarity

  describe('semantic similarity', () => {
    it('does not render semantic similarity card for non-Pro users', async () => {
      // The semantic similarity card requires subscriptionStore.isPro === true.
      // Our static mock sets isPro: false, so the card should NOT render.
      _comparisonBoats = [createBoat(1), createBoat(2)];
      await renderComparison();

      const card = screen.queryByTestId('semantic-similarity-card');
      expect(card).not.toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode gradient classes on the page container', async () => {
      await renderComparison();
      const page = screen.getByTestId('comparison-page');
      expect(page.className).toContain('dark:from-slate-900');
      expect(page.className).toContain('dark:via-slate-800');
      expect(page.className).toContain('dark:to-indigo-950');
    });
  });
});
