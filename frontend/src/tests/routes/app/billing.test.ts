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

// Mocks

const mockReplaceState = vi.fn();
vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: mockReplaceState }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/billing');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/billing' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Subscription store mock
const defaultStore = () => ({
  plans: [] as any[],
  currentSubscription: null as any,
  usage: null as any,
  billingHistory: [] as any[],
  currentPlan: undefined as any,
  upcomingBilling: null as any,
  loading: {
    plans: false,
    subscription: false,
    usage: false,
    billingHistory: false,
    subscribe: false,
    cancel: false,
    update: false,
    portal: false,
    checkout: false
  },
  errors: {
    plans: null as string | null,
    subscription: null as string | null,
    usage: null as string | null,
    billingHistory: null as string | null,
    upcomingBilling: null as string | null,
    subscribe: null as string | null,
    cancel: null as string | null,
    update: null as string | null,
    portal: null as string | null,
    checkout: null as string | null
  },
  limitError: { visible: false, feature: '', currentUsage: 0, limit: 0, suggestedPlan: '', suggestedPlanName: '' },
  isSubscribed: false,
  isPremium: false,
  isPro: false,
  isEnterprise: false,
  isCanceling: false,
  isTrialing: false,
  daysUntilRenewal: 0,
  fetchPlans: vi.fn().mockResolvedValue(undefined),
  fetchStatus: vi.fn().mockResolvedValue(undefined),
  fetchUsage: vi.fn().mockResolvedValue(undefined),
  fetchBillingHistory: vi.fn().mockResolvedValue(undefined),
  cancel: vi.fn().mockResolvedValue({ success: true }),
  refresh: vi.fn().mockResolvedValue(undefined),
  subscribe: vi.fn().mockResolvedValue({ success: true }),
  update: vi.fn().mockResolvedValue({ success: true }),
  reset: vi.fn(),
  clearErrors: vi.fn(),
  initialize: vi.fn().mockResolvedValue(undefined),
  getPlanById: vi.fn(),
  canUseFeature: vi.fn().mockReturnValue(false),
  hasReachedLimit: vi.fn().mockReturnValue(false),
  getUsagePercentage: vi.fn().mockReturnValue(0),
  handleLimitError: vi.fn(),
  dismissLimitError: vi.fn(),
  checkAndHandleLimitError: vi.fn().mockReturnValue(false),
  openBillingPortal: vi.fn().mockResolvedValue({ success: true }),
  createCheckoutSession: vi.fn().mockResolvedValue({ success: true })
});

let mockStore = defaultStore();

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  get subscriptionStore() {
    return mockStore;
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    user: { email: 'test@sailnexus.com', id: 'user-123', firstName: 'Test', lastName: 'User' },
    isAuthenticated: true,
    isAdmin: vi.fn().mockReturnValue(false),
    hasAnyRole: vi.fn().mockReturnValue(false)
  }
}));

const mockNotifications = { add: vi.fn() };
vi.mock('$lib/stores/toastStore.svelte', () => ({
  get notifications() {
    return mockNotifications;
  }
}));

// Mock formatPrice / isUnlimited / formatLimit so child components render without issues
vi.mock('$lib/types/subscription', () => ({
  formatPrice: (price: number, currency: string = 'USD') => `$${price.toFixed(2)}`,
  isUnlimited: (limit: number) => limit === -1,
  formatLimit: (limit: number) => (limit === -1 ? 'Unlimited' : String(limit)),
  isSubscriptionLimitError: () => false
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

// Helpers

function makePlan(overrides: Record<string, unknown> = {}) {
  return {
    id: 'pro',
    name: 'Pro',
    description: 'Pro plan',
    price: 29,
    currency: 'USD',
    interval: 'month',
    features: ['Unlimited favorites', 'Unlimited alerts', 'AI recommendations'],
    isPopular: true,
    trialPeriodDays: 0,
    maxFavorites: -1,
    maxAlerts: -1,
    maxSavedSearches: 10,
    canUseAI: true,
    canUseSMS: true,
    canExportCSV: true,
    canExportExcelPdf: true,
    canCreateScrapers: false,
    canAccessAPI: false,
    setupFee: 0,
    ...overrides
  };
}

function makeSubscription(overrides: Record<string, unknown> = {}) {
  return {
    id: 'sub_pro_123',
    planId: 'pro',
    status: 'active',
    currentPeriodStart: '2026-01-01T00:00:00Z',
    currentPeriodEnd: '2026-02-01T00:00:00Z',
    amount: 29,
    currency: 'USD',
    isActive: true,
    cancelAtPeriodEnd: false,
    ...overrides
  };
}

function makeUsage(overrides: Record<string, unknown> = {}) {
  return {
    planName: 'Pro',
    favoritesUsed: 12,
    maxFavorites: -1,
    alertsUsed: 5,
    maxAlerts: -1,
    savedSearchesUsed: 3,
    maxSavedSearches: 10,
    canUseAI: true,
    canUseSMS: true,
    canExportCSV: true,
    canExportExcelPdf: true,
    canCreateScrapers: false,
    canAccessAPI: false,
    periodStart: '2026-01-01',
    periodEnd: '2026-02-01',
    usagePercentage: 25,
    ...overrides
  };
}

async function renderBilling() {
  const Page = (await import('../../../routes/app/billing/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Billing Page (route-level)', () => {
  beforeEach(() => {
    mockStore = defaultStore();
    mockUrl = new URL('http://localhost/app/billing');
    mockReplaceState.mockReset();
    localStorage.clear();
  });

  // Data Loading

  describe('data loading', () => {
    it('calls all fetch methods on mount', { timeout: 30000 }, async () => {
      await renderBilling();

      expect(mockStore.fetchPlans).toHaveBeenCalled();
      expect(mockStore.fetchStatus).toHaveBeenCalled();
      expect(mockStore.fetchUsage).toHaveBeenCalled();
      expect(mockStore.fetchBillingHistory).toHaveBeenCalled();
    });
  });

  // Current Plan Display

  describe('current plan display', () => {
    it('renders billing page with pro subscription data', async () => {
      mockStore.isSubscribed = true;
      mockStore.isPro = true;
      mockStore.currentSubscription = makeSubscription();
      mockStore.currentPlan = makePlan();
      mockStore.usage = makeUsage();
      mockStore.plans = [makePlan()];

      await renderBilling();

      // The page should render without errors even with subscription data
      expect(document.body.textContent).toBeTruthy();
    });

    it('renders billing page with no subscription (free tier)', async () => {
      mockStore.isSubscribed = false;
      mockStore.currentSubscription = null;
      mockStore.currentPlan = undefined;

      await renderBilling();

      expect(document.body.textContent).toBeTruthy();
    });
  });

  // LocalStorage Hydration

  describe('localStorage hydration', () => {
    it('hydrates from localStorage when user_data is present', async () => {
      const userData = {
        subscription: { plan: 'Pro', status: 'active', nextBillingDate: '2026-03-01T00:00:00Z' },
        paymentMethod: { brand: 'mastercard', last4: '5555', expiryMonth: 6, expiryYear: 2029 }
      };
      localStorage.setItem('user_data', JSON.stringify(userData));

      await renderBilling();

      // fetchUsage is always called even with localStorage hydration
      expect(mockStore.fetchUsage).toHaveBeenCalled();
    });
  });

  // Success Notification

  describe('success notification', () => {
    it('shows success notification when URL has success=true', async () => {
      mockUrl = new URL('http://localhost/app/billing?success=true');
      await renderBilling();

      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success' })
      );
    });
  });

  // Error States

  describe('error states', () => {
    it('renders without crashing when store has errors', async () => {
      mockStore.errors.plans = 'Failed to load plans';
      mockStore.errors.subscription = 'Failed to load subscription';

      await renderBilling();

      expect(document.body.textContent).toBeTruthy();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('renders the billing page without errors in default mode', async () => {
      await renderBilling();
      // The billing page uses dark:* utility classes throughout.
      // We verify it renders successfully - the class-based theme is
      // controlled by the parent layout.
      expect(document.body.textContent).toBeTruthy();
    });
  });
});
