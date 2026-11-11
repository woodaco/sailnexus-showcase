import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';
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

let mockUrl = new URL('http://localhost/app/recommendations');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/recommendations' },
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
    get isPro() { return true; },
    get isFree() { return false; },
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

vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn(),
      scoped: vi.fn(() => scopedLogger),
      api: vi.fn()
    }
  };
});

vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Mock formatPrice from types/boat
vi.mock('$lib/types/boat', () => ({
  formatPrice: (price: number) => {
    if (price >= 1000000) return `$${(price / 1000000).toFixed(1)}M`;
    if (price >= 1000) return `$${(price / 1000).toFixed(0)}k`;
    return `$${price.toLocaleString()}`;
  }
}));

// Mock SignalR - must expose the full HubConnection surface that
// SignalRService.registerCommonHandlers depends on.
const mockHubConnection = {
  on: vi.fn(),
  off: vi.fn(),
  start: vi.fn().mockResolvedValue(undefined),
  stop: vi.fn().mockResolvedValue(undefined),
  invoke: vi.fn().mockResolvedValue(undefined),
  send: vi.fn().mockResolvedValue(undefined),
  onreconnecting: vi.fn(),
  onreconnected: vi.fn(),
  onclose: vi.fn(),
  state: 'Connected',
  connectionId: 'mock-connection-id',
  baseUrl: 'http://localhost'
};

// HubConnectionBuilder must be callable with `new`, so use a real class
// rather than an arrow-based mockImplementation (arrow functions aren't
// constructors). The individual methods return `this` for chaining and
// `.build()` returns the shared mockHubConnection.
class MockHubConnectionBuilder {
  withUrl() { return this; }
  withAutomaticReconnect() { return this; }
  configureLogging() { return this; }
  build() { return mockHubConnection; }
}

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: MockHubConnectionBuilder,
  LogLevel: { Information: 1, Trace: 0, Debug: 1, Warning: 3, Error: 4, Critical: 5, None: 6 },
  HubConnectionState: {
    Disconnected: 'Disconnected',
    Connecting: 'Connecting',
    Connected: 'Connected',
    Disconnecting: 'Disconnecting',
    Reconnecting: 'Reconnecting'
  },
  HttpTransportType: {
    None: 0,
    WebSockets: 1,
    ServerSentEvents: 2,
    LongPolling: 4
  },
  HubConnection: class MockHubConnection {}
}));

// Mock child components that have complex dependencies
vi.mock('$lib/components/recommendations/RecommendationCard.svelte', () => ({
  default: makeMockComponent()
}));
vi.mock('$lib/components/recommendations/RecommendationFilters.svelte', () => ({
  default: makeMockComponent()
}));
vi.mock('$lib/components/location/LocationIntelligencePanel.svelte', () => ({
  default: makeMockComponent()
}));
vi.mock('$lib/components/location/TripPlanningWizard.svelte', () => ({
  default: makeMockComponent()
}));
vi.mock('$lib/components/map/InteractiveMap.svelte', () => ({
  default: makeMockComponent()
}));
vi.mock('$lib/components/location/TravelOptionsModal.svelte', () => ({
  default: makeMockComponent()
}));

// Mock recommendations data
const mockRecommendations = [
  {
    boatId: 1,
    year: 2020,
    make: 'Beneteau',
    model: 'Oceanis 40',
    price: 250000,
    recommendationScore: 92,
    matchScore: 88,
    city: 'Annapolis',
    state: 'MD',
    country: 'USA',
    latitude: 38.97,
    longitude: -76.49,
    lengthOverall: 40,
    mainImageUrl: 'img1.jpg',
    dealScore: 8
  },
  {
    boatId: 2,
    year: 2019,
    make: 'Catalina',
    model: '355',
    price: 180000,
    recommendationScore: 85,
    matchScore: 80,
    city: 'San Diego',
    state: 'CA',
    country: 'USA',
    latitude: 32.71,
    longitude: -117.16,
    lengthOverall: 35,
    mainImageUrl: null,
    dealScore: 7
  }
];

const mockRecommendationResult = {
  recommendations: mockRecommendations,
  personalizationScore: { score: 78, dataPoints: 150 },
  insights: null,
  alternatives: [],
  marketContext: null
};

// Helpers

async function renderRecommendations() {
  // Mock fetch for recommendations API
  vi.spyOn(globalThis, 'fetch').mockImplementation((url: any) => {
    const urlStr = typeof url === 'string' ? url : url.toString();
    if (urlStr.includes('/recommendations/personalized')) {
      return Promise.resolve(new Response(JSON.stringify(mockRecommendationResult), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    if (urlStr.includes('/user-interactions')) {
      return Promise.resolve(new Response(JSON.stringify({ success: true }), {
        status: 200, headers: { 'Content-Type': 'application/json' }
      }));
    }
    return Promise.resolve(new Response('{}', { status: 200 }));
  });

  const Page = (await import('../../../routes/app/recommendations/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

async function renderRecommendationsEmpty() {
  vi.spyOn(globalThis, 'fetch').mockImplementation(() => {
    return Promise.resolve(new Response(JSON.stringify({
      recommendations: [],
      personalizationScore: null,
      insights: null,
      alternatives: [],
      marketContext: null
    }), {
      status: 200, headers: { 'Content-Type': 'application/json' }
    }));
  });

  const Page = (await import('../../../routes/app/recommendations/+page.svelte')).default;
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

describe('Recommendations Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.restoreAllMocks();
    // recommendationService now loads via apiService.get, which dedupes GETs by
    // endpoint across calls. Clear that cache so each test's fetch mock is hit
    // fresh (otherwise the empty-state renders reuse a prior non-empty result).
    apiService.invalidateCachedGets();
    mockUrl = new URL('http://localhost/app/recommendations');
  });

  describe('rendering', () => {
    it('renders the recommendations page container', { timeout: 30000 }, async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-page')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderRecommendations();
      await waitFor(() => {
        expect(document.title).toBe('AI Recommendations — SailNexus');
      });
    });

    it('displays the AI Recommendations heading', async () => {
      await renderRecommendations();
      expect(screen.getByText('AI Recommendations')).toBeInTheDocument();
    });

    it('displays the page description', async () => {
      await renderRecommendations();
      expect(screen.getByText(/Personalized sailboat recommendations/i)).toBeInTheDocument();
    });
  });

  describe('connection status', () => {
    it('shows the connection status indicator', async () => {
      await renderRecommendations();
      // Connection status text should be present. The mocked SignalR
      // connection reports state === Connected so the indicator settles on
      // 'connected' once onMount finishes.
      expect(screen.getByText(/^(connected|connecting|disconnected)$/)).toBeInTheDocument();
    });
  });

  describe('controls', () => {
    it('renders the Filters button', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-filters-trigger')).toBeInTheDocument();
    });

    it('renders the Refresh button', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-refresh')).toBeInTheDocument();
    });

    it('renders the Live Updates checkbox', async () => {
      await renderRecommendations();
      expect(screen.getByLabelText('Live Updates')).toBeInTheDocument();
    });
  });

  describe('tab navigation', () => {
    it('renders the Recommendations tab', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-tab-recommendations')).toBeInTheDocument();
    });

    it('renders the Location Intel tab', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-tab-location')).toBeInTheDocument();
    });

    it('renders the Market Insights tab', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-tab-insights')).toBeInTheDocument();
    });

    it('renders the Alternatives tab', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-tab-alternatives')).toBeInTheDocument();
    });

    it('renders the Market Context tab', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-tab-context')).toBeInTheDocument();
    });
  });

  describe('recommendations list', () => {
    it('renders recommendation cards when data is loaded', async () => {
      await renderRecommendations();
      const cards = screen.getAllByTestId('recommendation-card');
      expect(cards.length).toBe(2);
    });

    it('renders the recommendations grid container', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-grid')).toBeInTheDocument();
    });

    it('displays view mode toggle buttons', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-view-grid')).toBeInTheDocument();
      expect(screen.getByTestId('recommendations-view-list')).toBeInTheDocument();
    });
  });

  describe('summary stats', () => {
    it('displays the recommendations count card', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-count')).toBeInTheDocument();
    });

    it('displays the average score card', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-avg-score')).toBeInTheDocument();
    });

    it('displays the average price card', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-avg-price')).toBeInTheDocument();
    });
  });

  describe('personalization score', () => {
    it('displays the personalization score card when available', async () => {
      await renderRecommendations();
      expect(screen.getByTestId('recommendations-personalization-score')).toBeInTheDocument();
    });

    it('shows the personalization percentage', async () => {
      await renderRecommendations();
      const scoreCard = screen.getByTestId('recommendations-personalization-score');
      expect(scoreCard.textContent).toContain('78%');
    });

    it('shows the data points count', async () => {
      await renderRecommendations();
      const scoreCard = screen.getByTestId('recommendations-personalization-score');
      expect(scoreCard.textContent).toContain('150 data points');
    });
  });

  describe('empty state', () => {
    it('shows empty state when no recommendations are available', async () => {
      await renderRecommendationsEmpty();
      expect(screen.getByTestId('recommendations-empty-state')).toBeInTheDocument();
    });

    it('displays helpful message in empty state', async () => {
      await renderRecommendationsEmpty();
      expect(screen.getByText('No Recommendations Available')).toBeInTheDocument();
    });

    it('shows Update Preferences button in empty state', async () => {
      await renderRecommendationsEmpty();
      expect(screen.getByText('Update Preferences')).toBeInTheDocument();
    });
  });

  describe('data loading', () => {
    it('calls fetch to load personalized recommendations', async () => {
      await renderRecommendations();
      const calls = vi.mocked(globalThis.fetch).mock.calls;
      const recCalls = calls.filter(c => String(c[0]).includes('/recommendations/personalized'));
      expect(recCalls.length).toBeGreaterThan(0);
    });
  });
});
