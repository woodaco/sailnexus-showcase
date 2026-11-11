import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/svelte';
import { tick } from 'svelte';

// Mocks

const mockGoto = vi.fn();
vi.mock('$app/navigation', () => ({ goto: mockGoto }));

vi.mock('$app/stores', () => ({
  page: { subscribe: vi.fn() }
}));

// Mutable store objects so tests can reassign properties
const mockSubscriptionStore = {
  plans: [] as any[],
  currentSubscription: null as any,
  loading: { plans: false, subscription: false, checkout: false },
  errors: { plans: null as string | null },
  fetchPlans: vi.fn().mockResolvedValue(undefined),
  fetchStatus: vi.fn().mockResolvedValue(undefined),
  fetchUsage: vi.fn().mockResolvedValue(undefined),
  createCheckoutSession: vi.fn().mockResolvedValue({ success: false }),
  reset: vi.fn()
};

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: mockSubscriptionStore
}));

const mockAuthStore = {
  isAuthenticated: false,
  user: null as any,
  isAdmin: vi.fn().mockReturnValue(false)
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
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

// Helpers

function makePlan(overrides: Record<string, unknown> = {}) {
  return {
    id: 'free',
    name: 'Free',
    price: 0,
    interval: 'month',
    currency: 'USD',
    description: 'Get started with basic features',
    features: ['Browse ALL listings', '5 saved favorites'],
    isPopular: false,
    maxFavorites: 5,
    maxAlerts: 1,
    maxSavedSearches: 1,
    canUseAI: false,
    canUseSMS: false,
    canExportCSV: false,
    canExportExcelPdf: false,
    canCreateScrapers: false,
    canAccessAPI: false,
    trialPeriodDays: 0,
    setupFee: 0,
    ...overrides
  };
}

const defaultPlans = [
  makePlan({ id: 'free', name: 'Free', price: 0 }),
  makePlan({ id: 'pro', name: 'Pro', price: 29, annualPrice: 290, isPopular: true, features: ['AI-powered recommendations', 'Unlimited alerts'], trialPeriodDays: 14 }),
  makePlan({ id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990, features: ['Everything in Pro', 'Custom scrapers'] })
];

// Pre-loaded module reference (avoids cold-start compilation timeout)
let PricingPage: typeof import('../+page.svelte').default;

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderPricingPage() {
  const result = render(PricingPage);
  await flushAsync();
  return result;
}

// Tests

describe('Pricing Page', () => {
  beforeAll(async () => {
    const mod = await import('../+page.svelte');
    PricingPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockSubscriptionStore.plans = [];
    mockSubscriptionStore.currentSubscription = null;
    mockSubscriptionStore.loading = { plans: false, subscription: false, checkout: false };
    mockSubscriptionStore.errors = { plans: null };
    mockSubscriptionStore.fetchPlans.mockResolvedValue(undefined);
    mockSubscriptionStore.fetchStatus.mockResolvedValue(undefined);
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false });
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.user = null;
    mockGoto.mockClear();
  });

  // Rendering

  describe('rendering', () => {
    it('renders the page heading', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Find Your Perfect Plan')).toBeInTheDocument();
    });

    it('renders the page subtitle', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText(/casual browsers to professional dealers/)).toBeInTheDocument();
    });

    it('renders the transparent pricing badge', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText(/Simple, transparent pricing/)).toBeInTheDocument();
    });

    it('renders billing toggle with Monthly and Annual buttons', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Monthly')).toBeInTheDocument();
      expect(screen.getByText('Annual')).toBeInTheDocument();
    });

    it('renders the annual discount label in billing toggle', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      // "Save 17%" appears in the billing toggle area (and possibly in plan cards)
      const billingToggle = document.querySelector('.billing-toggle');
      expect(billingToggle).toBeInTheDocument();
      const saveText = within(billingToggle as HTMLElement).getByText('Save 17%');
      expect(saveText).toBeInTheDocument();
    });

    it('renders "Why Choose SailNexus?" section', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Why Choose SailNexus?')).toBeInTheDocument();
    });

    it('renders the three value proposition items', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('AI-Powered Intelligence')).toBeInTheDocument();
      expect(screen.getByText('Secure & Private')).toBeInTheDocument();
      expect(screen.getByText('Dedicated Support')).toBeInTheDocument();
    });

    it('renders the FAQ section heading', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Frequently Asked Questions')).toBeInTheDocument();
    });

    it('renders money-back guarantee badge', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('30-day money-back guarantee')).toBeInTheDocument();
    });

    it('renders CTA section with dream boat heading', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Ready to find your dream boat?')).toBeInTheDocument();
    });
  });

  // Loading / Error States
  // W13-1: plans load exclusively from the subscriptionStore (which fetches
  // /api/subscription/plans). There are no client-side default plans. The
  // page renders an honest loading spinner while plans are empty + loading,
  // an error+retry panel while plans are empty + errored, and the plan
  // cards only once the store has plans.

  describe('loading and error states', () => {
    it('shows the loading spinner when plans are empty and loading flag is true', async () => {
      mockSubscriptionStore.loading = { plans: true, subscription: false, checkout: false };
      await renderPricingPage();

      // No client-side defaults — the honest spinner is shown instead.
      expect(screen.queryByTestId('plan-card-free')).not.toBeInTheDocument();
      expect(document.querySelector('.animate-spin')).toBeInTheDocument();
    });

    it('shows the error panel with retry when plans are empty and an error is set', async () => {
      mockSubscriptionStore.errors = { plans: 'Failed to load plans from server' };
      await renderPricingPage();

      // The real failure surfaces instead of a confidently-wrong default card.
      expect(screen.queryByTestId('plan-card-free')).not.toBeInTheDocument();
      expect(screen.getByText('Failed to load plans from server')).toBeInTheDocument();
      expect(screen.getByText('Try Again')).toBeInTheDocument();
    });

    it('shows the plan cards (not the spinner) when plans are loaded', async () => {
      // Once plans are present the cards render even if a stale loading flag lingers.
      mockSubscriptionStore.plans = defaultPlans;
      mockSubscriptionStore.loading = { plans: true, subscription: false, checkout: false };
      await renderPricingPage();

      expect(screen.getByTestId('plan-card-free')).toBeInTheDocument();
    });

    it('does not render plan cards or leak the raw error when fetchPlans rejects on mount', async () => {
      // fetchPlans owns its own error state; the page swallows the throw and
      // keeps the (empty) store as the single source of truth.
      mockSubscriptionStore.fetchPlans.mockRejectedValueOnce(new Error('Network error'));
      await renderPricingPage();

      expect(screen.queryByTestId('plan-card-free')).not.toBeInTheDocument();
      expect(screen.queryByText('Network error')).not.toBeInTheDocument();
    });

    it('always calls fetchPlans on mount even when the store already has plans', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      // Component always attempts to fetch real plans from API
      expect(mockSubscriptionStore.fetchPlans).toHaveBeenCalledTimes(1);
    });
  });

  // Plan Cards

  describe('plan cards', () => {
    it('renders plan cards when plans are loaded', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByTestId('plan-card-free')).toBeInTheDocument();
      expect(screen.getByTestId('plan-card-pro')).toBeInTheDocument();
      expect(screen.getByTestId('plan-card-enterprise')).toBeInTheDocument();
    });

    it('sorts plans by price (lowest first)', async () => {
      mockSubscriptionStore.plans = [
        makePlan({ id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 }),
        makePlan({ id: 'free', name: 'Free', price: 0 }),
        makePlan({ id: 'pro', name: 'Pro', price: 29, annualPrice: 290 })
      ];
      await renderPricingPage();

      const cards = screen.getAllByTestId(/^plan-card-/);
      expect(cards).toHaveLength(3);
      expect(cards[0]).toHaveAttribute('data-testid', 'plan-card-free');
      expect(cards[1]).toHaveAttribute('data-testid', 'plan-card-pro');
      expect(cards[2]).toHaveAttribute('data-testid', 'plan-card-enterprise');
    });

    it('shows popular badge on the popular plan', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByTestId('popular-badge')).toBeInTheDocument();
    });

    it('renders no plan cards when the store is empty (no client-side defaults)', async () => {
      mockSubscriptionStore.plans = [];
      mockSubscriptionStore.loading = { plans: false, subscription: false, checkout: false };
      mockSubscriptionStore.errors = { plans: null };
      await renderPricingPage();

      // W13-1: the store is the single source of truth — an empty store
      // yields no plan cards rather than confidently-wrong defaults.
      expect(screen.queryByTestId('plan-card-free')).not.toBeInTheDocument();
      expect(screen.queryAllByTestId(/^plan-card-/)).toHaveLength(0);
    });

    it('displays plan names within the cards', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const names = screen.getAllByTestId('plan-name');
      const nameTexts = names.map(el => el.textContent);
      expect(nameTexts).toContain('Free');
      expect(nameTexts).toContain('Pro');
      expect(nameTexts).toContain('Enterprise');
    });

    it('displays plan features in the cards', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const featureLists = screen.getAllByTestId('plan-features');
      expect(featureLists.length).toBe(3);
    });

    it('shows current plan badge when user has a subscription', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      mockSubscriptionStore.currentSubscription = { planId: 'pro' };
      await renderPricingPage();

      expect(screen.getByTestId('current-badge')).toBeInTheDocument();
    });
  });

  // Billing Toggle

  describe('billing toggle', () => {
    it('Monthly is selected by default', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const monthlyButton = screen.getByText('Monthly');
      expect(monthlyButton.classList.toString()).toContain('bg-background');
    });

    it('clicking Annual toggles annual billing mode', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const annualButton = screen.getByText('Annual');
      await fireEvent.click(annualButton);
      await tick();

      expect(annualButton.classList.toString()).toContain('bg-background');
    });

    it('clicking Monthly returns to monthly billing', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await tick();
      await fireEvent.click(screen.getByText('Monthly'));
      await tick();

      const monthlyButton = screen.getByText('Monthly');
      expect(monthlyButton.classList.toString()).toContain('bg-background');
    });

    it('annual toggle shows savings badge on paid plan cards', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await tick();

      const savingsBadges = screen.getAllByTestId('savings-badge');
      // Should show savings badge on paid plans (pro and enterprise)
      expect(savingsBadges.length).toBeGreaterThanOrEqual(1);
    });

    // S05 (FIND-082): annual pricing is the catalog's, and checkout bills annually.

    it('S05: annual shows the catalog annual price per year', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await tick();

      const pro = within(screen.getByTestId('plan-card-pro'));
      expect(pro.getByTestId('plan-price')).toHaveTextContent('$290');
      expect(pro.getByTestId('plan-interval')).toHaveTextContent('per year');
      expect(pro.getByTestId('savings-badge')).toHaveTextContent('Save 17%');
    });

    it('S05: a plan with no annual price stays monthly under the annual toggle', async () => {
      mockSubscriptionStore.plans = [
        makePlan({ id: 'free', name: 'Free', price: 0 }),
        makePlan({ id: 'pro', name: 'Pro', price: 29, annualPrice: 290 }),
        makePlan({ id: 'basic', name: 'Basic', price: 9 })
      ];
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await tick();

      const basic = within(screen.getByTestId('plan-card-basic'));
      expect(basic.getByTestId('plan-price')).toHaveTextContent('$9');
      expect(basic.getByTestId('plan-interval')).toHaveTextContent('per month');
      expect(basic.queryByTestId('savings-badge')).not.toBeInTheDocument();
      expect(basic.getByTestId('monthly-only-note')).toBeInTheDocument();
    });

    it('S05: selecting a plan under the annual toggle checks out on the annual interval', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await tick();
      await fireEvent.click(within(screen.getByTestId('plan-card-pro')).getByTestId('plan-button'));
      await flushAsync();

      expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('pro', 'year');
    });

    it('S05: selecting a plan under the monthly toggle checks out monthly', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(within(screen.getByTestId('plan-card-enterprise')).getByTestId('plan-button'));
      await flushAsync();

      expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('enterprise', 'month');
    });
  });

  // Feature Comparison

  describe('feature comparison', () => {
    it('shows "Compare all features" button', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Compare all features')).toBeInTheDocument();
    });

    it('comparison table is hidden by default', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.queryByTestId('feature-comparison-table')).not.toBeInTheDocument();
    });

    it('clicking "Compare all features" shows the comparison table', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Compare all features'));
      await tick();

      expect(screen.getByTestId('feature-comparison-table')).toBeInTheDocument();
    });

    it('toggle text changes to "Hide comparison" when table is shown', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Compare all features'));
      await tick();

      expect(screen.getByText('Hide comparison')).toBeInTheDocument();
    });

    it('clicking "Hide comparison" hides the table again', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Compare all features'));
      await tick();
      await fireEvent.click(screen.getByText('Hide comparison'));
      await tick();

      expect(screen.queryByTestId('feature-comparison-table')).not.toBeInTheDocument();
    });

    it('comparison table contains expected feature rows', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Compare all features'));
      await tick();

      const table = screen.getByTestId('feature-comparison-table');
      expect(within(table).getByText('Saved favorites')).toBeInTheDocument();
      expect(within(table).getByText('Price alerts')).toBeInTheDocument();
      expect(within(table).getByText('AI recommendations')).toBeInTheDocument();
      expect(within(table).getByText('API access')).toBeInTheDocument();
    });

    it('comparison table shows column headers for plan tiers', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Compare all features'));
      await tick();

      const table = screen.getByTestId('feature-comparison-table');
      expect(within(table).getByText('Feature')).toBeInTheDocument();
    });
  });

  // FAQ Accordion

  describe('FAQ accordion', () => {
    it('renders all FAQ questions', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Can I upgrade or downgrade at any time?')).toBeInTheDocument();
      expect(screen.getByText('What payment methods do you accept?')).toBeInTheDocument();
      expect(screen.getByText('Is there a free trial?')).toBeInTheDocument();
      expect(screen.getByText('What happens when I cancel?')).toBeInTheDocument();
      expect(screen.getByText('Do you offer refunds?')).toBeInTheDocument();
    });

    it('FAQ answers are hidden by default', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.queryByText(/You can change your plan at any time/)).not.toBeInTheDocument();
    });

    it('clicking a FAQ question reveals its answer', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Can I upgrade or downgrade at any time?'));
      await tick();

      expect(screen.getByText(/You can change your plan at any time/)).toBeInTheDocument();
    });

    it('clicking the same FAQ question again hides its answer', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const question = screen.getByText('Can I upgrade or downgrade at any time?');
      await fireEvent.click(question);
      await tick();
      expect(screen.getByText(/You can change your plan at any time/)).toBeInTheDocument();

      await fireEvent.click(question);
      await tick();
      expect(screen.queryByText(/You can change your plan at any time/)).not.toBeInTheDocument();
    });

    it('opening a second FAQ closes the first one', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Can I upgrade or downgrade at any time?'));
      await tick();
      expect(screen.getByText(/You can change your plan at any time/)).toBeInTheDocument();

      await fireEvent.click(screen.getByText('What payment methods do you accept?'));
      await tick();
      expect(screen.getByText(/We accept all major credit cards/)).toBeInTheDocument();
      expect(screen.queryByText(/You can change your plan at any time/)).not.toBeInTheDocument();
    });

    it('FAQ question for refunds reveals refund policy', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Do you offer refunds?'));
      await tick();

      expect(screen.getByText(/30-day money-back guarantee on all paid plans/)).toBeInTheDocument();
    });
  });

  // CTA Section

  describe('CTA section', () => {
    it('shows "Get Started Free" and "Sign In" for unauthenticated users', async () => {
      mockAuthStore.isAuthenticated = false;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByText('Get Started Free')).toBeInTheDocument();
      expect(screen.getByText('Sign In')).toBeInTheDocument();
    });

    it('shows "Go to Dashboard" for authenticated users', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const dashboardButtons = screen.getAllByText('Go to Dashboard');
      expect(dashboardButtons.length).toBeGreaterThanOrEqual(1);
    });

    it('"Get Started Free" navigates to /register', async () => {
      mockAuthStore.isAuthenticated = false;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Get Started Free'));
      expect(mockGoto).toHaveBeenCalledWith('/register');
    });

    it('"Sign In" navigates to /login', async () => {
      mockAuthStore.isAuthenticated = false;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Sign In'));
      expect(mockGoto).toHaveBeenCalledWith('/login');
    });

    it('"Go to Dashboard" CTA navigates to /app for authenticated users', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      const dashButtons = screen.getAllByText('Go to Dashboard');
      await fireEvent.click(dashButtons[0]);
      expect(mockGoto).toHaveBeenCalledWith('/app');
    });

    it('does not show Sign In for authenticated users', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.queryByText('Sign In')).not.toBeInTheDocument();
    });
  });

  // S03 (FIND-083): one live subscription per user

  describe('plan select for an existing subscriber', () => {
    function planButton(planId: string): HTMLElement {
      return within(screen.getByTestId(`plan-card-${planId}`)).getByTestId('plan-button');
    }

    it('routes SUBSCRIPTION_EXISTS to plan change on Billing, not to a second checkout', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      mockSubscriptionStore.createCheckoutSession.mockResolvedValue({
        success: false,
        error: 'You already have a pro subscription (active).',
        code: 'SUBSCRIPTION_EXISTS',
        existing: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
      });
      await renderPricingPage();

      await fireEvent.click(planButton('enterprise'));
      await flushAsync();

      expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('enterprise', 'month');
      expect(mockGoto).toHaveBeenCalledWith('/app/billing?change_plan=enterprise&billing=monthly');
      expect(mockGoto).not.toHaveBeenCalledWith(expect.stringMatching(/^\/checkout/));
    });

    it('S05 review: carries the Annual toggle through to plan change on Billing', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      mockSubscriptionStore.createCheckoutSession.mockResolvedValue({
        success: false,
        error: 'You already have a pro subscription (active).',
        code: 'SUBSCRIPTION_EXISTS',
        existing: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
      });
      await renderPricingPage();

      await fireEvent.click(screen.getByText('Annual'));
      await fireEvent.click(planButton('enterprise'));
      await flushAsync();

      expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('enterprise', 'year');
      expect(mockGoto).toHaveBeenCalledWith('/app/billing?change_plan=enterprise&billing=annual');
    });

    it('still falls back to the checkout page when Stripe is unavailable', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false, error: 'Stripe not configured' });
      await renderPricingPage();

      await fireEvent.click(planButton('enterprise'));
      await flushAsync();

      expect(mockGoto).toHaveBeenCalledWith('/checkout?plan=enterprise');
    });
  });

  // onMount Behavior

  describe('onMount behavior', () => {
    it('calls fetchPlans on mount', async () => {
      await renderPricingPage();

      expect(mockSubscriptionStore.fetchPlans).toHaveBeenCalledTimes(1);
    });

    it('calls fetchStatus when user is authenticated', async () => {
      mockAuthStore.isAuthenticated = true;
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await waitFor(() => {
        expect(mockSubscriptionStore.fetchStatus).toHaveBeenCalled();
      });
    });

    it('does not call fetchStatus when user is not authenticated', async () => {
      mockAuthStore.isAuthenticated = false;
      await renderPricingPage();

      expect(mockSubscriptionStore.fetchStatus).not.toHaveBeenCalled();
    });

    it('does not inject client-side defaults when the API returns no plans', async () => {
      mockSubscriptionStore.fetchPlans.mockImplementation(async () => {
        // plans stay empty
      });
      await renderPricingPage();

      // W13-1: the page never back-fills the store with hardcoded defaults.
      expect(mockSubscriptionStore.plans.length).toBe(0);
      expect(screen.queryAllByTestId(/^plan-card-/)).toHaveLength(0);
    });
  });

  // Contact Sales Modal

  describe('contact sales modal', () => {
    it('does not show contact sales modal initially', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('enterprise plan card has a "Contact Sales" link', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      expect(screen.getByTestId('contact-sales')).toBeInTheDocument();
    });

    it('clicking "Contact Sales" opens the modal', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByTestId('contact-sales'));
      await tick();

      expect(screen.getByRole('dialog')).toBeInTheDocument();
      expect(screen.getByText('Contact Sales', { selector: 'h2' })).toBeInTheDocument();
    });

    it('clicking "Close" in modal dismisses it', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByTestId('contact-sales'));
      await tick();
      expect(screen.getByRole('dialog')).toBeInTheDocument();

      await fireEvent.click(screen.getByText('Close'));
      await tick();

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('contact sales modal contains email sales button', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await fireEvent.click(screen.getByTestId('contact-sales'));
      await tick();

      expect(screen.getByText('Email Sales')).toBeInTheDocument();
    });
  });

  // Page Metadata

  describe('page metadata', () => {
    it('sets the page title', async () => {
      mockSubscriptionStore.plans = defaultPlans;
      await renderPricingPage();

      await waitFor(() => {
        expect(document.title).toBe('Pricing — SailNexus');
      });
    });
  });
});
