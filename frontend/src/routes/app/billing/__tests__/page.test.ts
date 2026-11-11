import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/svelte';
import { tick } from 'svelte';

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

const mockReplaceState = vi.fn();
vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: mockReplaceState }));

// Build a minimal $page store mock. The billing page reads $page.url.searchParams.
let mockUrl = new URL('http://localhost/app/billing');

// Use a plain function (not vi.fn) for subscribe so mockReset does not clear it.
const mockPageStore = {
  subscribe(fn: (val: unknown) => void) {
    const val = {
      url: mockUrl,
      params: {},
      route: { id: '/app/billing' },
      status: 200,
      error: null,
      data: {},
      form: null
    };
    fn(val);
    return () => {};
  }
};
vi.mock('$app/stores', () => ({ page: mockPageStore }));

// Mock the subscriptionStore as a plain object whose properties we control per-test.
// We reset it in beforeEach so every test starts from a known baseline.
const defaultStore = () => ({
  plans: [] as any[],
  currentSubscription: null as any,
  usage: null as any,
  billingHistory: [] as any[],
  pastDue: null as any,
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

const mockNotifications = { add: vi.fn() };
vi.mock('$lib/stores/toastStore.svelte', () => ({
  get notifications() {
    return mockNotifications;
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    user: { email: 'test@test.com', id: '1' },
    isAuthenticated: true,
    isAdmin: vi.fn().mockReturnValue(false),
    hasAnyRole: vi.fn().mockReturnValue(false)
  }
}));

// Mock formatPrice / isUnlimited / formatLimit so child components render without issues
vi.mock('$lib/types/subscription', () => ({
  formatPrice: (price: number, currency: string = 'USD') => `$${price.toFixed(2)}`,
  isUnlimited: (limit: number) => limit === -1,
  formatLimit: (limit: number) => (limit === -1 ? 'Unlimited' : String(limit)),
  isSubscriptionLimitError: () => false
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

function makeInvoice(overrides: Record<string, unknown> = {}) {
  return {
    id: 'inv_001',
    date: '2026-01-15T00:00:00Z',
    description: 'Pro Plan - Monthly',
    amount: 29,
    currency: 'USD',
    status: 'paid',
    invoiceNumber: 'INV-2026-001',
    invoiceUrl: 'https://stripe.com/invoice/1',
    downloadUrl: 'https://stripe.com/invoice/1/pdf',
    periodStart: '2026-01-01T00:00:00Z',
    periodEnd: '2026-02-01T00:00:00Z',
    subtotal: 19,
    tax: 0,
    total: 19,
    ...overrides
  };
}

async function renderBillingPage() {
  const BillingPage = (await import('../+page.svelte')).default;
  const result = render(BillingPage);
  // The component's onMount is async and awaits Promise.allSettled.
  // We need to flush all microtasks so the onMount body completes,
  // then tick to let Svelte process any resulting state updates.
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Billing Page', () => {
  beforeEach(() => {
    mockStore = defaultStore();
    mockUrl = new URL('http://localhost/app/billing');
    mockReplaceState.mockReset();
    localStorage.clear();
  });

  // Data Loading

  describe('data loading on mount', () => {
    // The first render in the suite pays the Vite module transform cost (~10s).
    it('calls fetchUsage on mount when no localStorage data', { timeout: 60000 }, async () => {
      await renderBillingPage();

      // fetchUsage is always called regardless of localStorage hydration
      expect(mockStore.fetchUsage).toHaveBeenCalled();
    });

    it('calls fetchPlans when no localStorage hydrated plans', async () => {
      await renderBillingPage();

      expect(mockStore.fetchPlans).toHaveBeenCalled();
    });

    it('calls fetchStatus when no localStorage hydrated subscription', async () => {
      await renderBillingPage();

      expect(mockStore.fetchStatus).toHaveBeenCalled();
    });

    it('calls fetchBillingHistory when no localStorage hydrated billing history', async () => {
      await renderBillingPage();

      expect(mockStore.fetchBillingHistory).toHaveBeenCalled();
    });

    it('hydrates from localStorage when user_data is present', async () => {
      // localStorage hydration only runs in e2e_mode per the billing page's
      // onMount guard (see src/routes/app/billing/+page.svelte:101).
      localStorage.setItem('e2e_mode', '1');
      const userData = {
        subscription: { plan: 'Pro', status: 'active', nextBillingDate: '2026-03-01T00:00:00Z' },
        paymentMethod: { brand: 'mastercard', last4: '5555', expiryMonth: 6, expiryYear: 2029 }
      };
      localStorage.setItem('user_data', JSON.stringify(userData));

      await renderBillingPage();

      // When localStorage has data, the store's currentSubscription gets set directly
      expect(mockStore.currentSubscription).not.toBeNull();
      expect(mockStore.currentSubscription?.planId).toBe('pro');
      expect(mockStore.currentSubscription?.status).toBe('active');
    });
  });

  // Success Notification

  describe('success notification', () => {
    it('shows success alert when URL has ?success=true', async () => {
      mockUrl = new URL('http://localhost/app/billing?success=true');

      await renderBillingPage();

      const successMessage = screen.getByTestId('success-message');
      expect(successMessage).toBeInTheDocument();
    });

    it('calls replaceState to strip success param from URL', async () => {
      mockUrl = new URL('http://localhost/app/billing?success=true');

      await renderBillingPage();

      // replaceState is called with the current window.location.href (minus ?success)
      expect(mockReplaceState).toHaveBeenCalledWith(
        expect.any(String),
        {}
      );
      // The URL passed to replaceState should not contain the success param
      const calledUrl = mockReplaceState.mock.calls[0][0];
      expect(calledUrl).not.toContain('success=true');
    });

    it('does not show success alert when no success param', async () => {
      await renderBillingPage();

      expect(screen.queryByTestId('success-message')).not.toBeInTheDocument();
    });
  });

  // Page Layout

  describe('page layout', () => {
    it('renders page title and description', async () => {
      await renderBillingPage();

      expect(screen.getByText('Billing & Subscription')).toBeInTheDocument();
      expect(screen.getByText('Manage your subscription, usage, and payment methods')).toBeInTheDocument();
    });

    it('renders the page container with testid', async () => {
      await renderBillingPage();

      expect(screen.getByTestId('subscription-management-page')).toBeInTheDocument();
    });

    it('renders the Refresh button', async () => {
      await renderBillingPage();

      expect(screen.getByText('Refresh')).toBeInTheDocument();
    });
  });

  // Subscription Display (CurrentPlanCard)

  describe('subscription display', () => {
    it('shows current plan name when subscription is present', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.currentPlan = makePlan();

      await renderBillingPage();

      expect(screen.getByTestId('current-plan-name')).toHaveTextContent('Pro');
    });

    it('shows "Free" when no subscription exists', async () => {
      mockStore.currentSubscription = null;
      mockStore.currentPlan = undefined;

      await renderBillingPage();

      expect(screen.getByTestId('current-plan-name')).toHaveTextContent('Free');
    });

    it('shows Active status badge for active subscription', async () => {
      mockStore.currentSubscription = makeSubscription({ status: 'active' });
      mockStore.currentPlan = makePlan();

      await renderBillingPage();

      const statusBadge = screen.getByTestId('subscription-status');
      expect(statusBadge).toHaveTextContent('Active');
    });

    it('shows Free badge when no subscription', async () => {
      mockStore.currentSubscription = null;
      mockStore.currentPlan = undefined;

      await renderBillingPage();

      const statusBadge = screen.getByTestId('subscription-status');
      expect(statusBadge).toHaveTextContent('Free');
    });

    it('shows plan price and billing period', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.currentPlan = makePlan({ price: 29, interval: 'month' });

      await renderBillingPage();

      expect(screen.getByTestId('current-plan-price')).toHaveTextContent('$29.00');
      expect(screen.getByTestId('billing-period')).toHaveTextContent('/month');
    });

    it('S05: an annual subscription shows its yearly amount per year, not the monthly catalog price', async () => {
      mockStore.currentSubscription = makeSubscription({ amount: 290, interval: 'year' });
      mockStore.currentPlan = makePlan({ price: 29, interval: 'month', annualPrice: 290 });

      await renderBillingPage();

      expect(screen.getByTestId('current-plan-price')).toHaveTextContent('$290.00');
      expect(screen.getByTestId('billing-period')).toHaveTextContent('/year');
    });

    it('S05: Change Plan quotes annual prices to an annual subscriber', async () => {
      mockStore.currentSubscription = makeSubscription({ amount: 290, interval: 'year' });
      mockStore.currentPlan = makePlan({ price: 29, annualPrice: 290 });
      mockStore.plans = [
        makePlan({ id: 'pro', price: 29, annualPrice: 290 }),
        makePlan({ id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 })
      ];

      await renderBillingPage();
      await fireEvent.click(screen.getAllByTestId('change-plan-button')[0]);
      await tick();

      expect(screen.getByTestId('plan-option-price-enterprise')).toHaveTextContent('$990/yr');
      expect(screen.getByTestId('plan-option-price-pro')).toHaveTextContent('$290/yr');
      expect(screen.getByTestId('plan-option-price-free')).toHaveTextContent('$0/mo');
    });
  });

  // Usage Display (UsageProgressBar)

  describe('usage display', () => {
    it('renders usage labels when usage data is present', async () => {
      mockStore.usage = makeUsage();
      mockStore.loading.usage = false;

      await renderBillingPage();

      expect(screen.getByText('Favorites')).toBeInTheDocument();
      expect(screen.getByText('Price Alerts')).toBeInTheDocument();
      expect(screen.getByText('Saved Searches')).toBeInTheDocument();
    });

    it('shows Unlimited text for unlimited limits', async () => {
      mockStore.usage = makeUsage({ maxFavorites: -1, maxAlerts: -1 });
      mockStore.loading.usage = false;

      await renderBillingPage();

      const unlimitedElements = screen.getAllByText(/Unlimited/);
      expect(unlimitedElements.length).toBeGreaterThan(0);
    });

    it('shows loading skeletons when usage is loading', async () => {
      mockStore.loading.usage = true;

      await renderBillingPage();

      // Loading state shows pulse animation divs, should not show usage labels
      expect(screen.queryByText('Favorites')).not.toBeInTheDocument();
    });

    it('shows error message when usage fails to load', async () => {
      mockStore.errors.usage = 'Failed to load usage';
      mockStore.loading.usage = false;

      await renderBillingPage();

      expect(screen.getByText('Unable to load usage data')).toBeInTheDocument();
    });
  });

  // Billing History (InvoiceTable)

  describe('billing history', () => {
    it('renders invoice table with data', async () => {
      mockStore.billingHistory = [makeInvoice()];
      mockStore.loading.billingHistory = false;

      await renderBillingPage();

      expect(screen.getByTestId('billing-history')).toBeInTheDocument();
      expect(screen.getAllByText('Pro Plan - Monthly').length).toBeGreaterThan(0);
    });

    it('shows "No invoices yet" when billing history is empty', async () => {
      mockStore.billingHistory = [];
      mockStore.loading.billingHistory = false;

      await renderBillingPage();

      expect(screen.getByText('No invoices yet')).toBeInTheDocument();
    });

    it('shows invoice row with status badge', async () => {
      mockStore.billingHistory = [makeInvoice({ status: 'paid' })];
      mockStore.loading.billingHistory = false;

      await renderBillingPage();

      const invoiceRow = screen.getByTestId('invoice-row');
      expect(invoiceRow).toBeInTheDocument();
      expect(within(invoiceRow).getByText('Paid')).toBeInTheDocument();
    });
  });

  // Payment Methods

  describe('payment methods (S09: Stripe-hosted portal, FIND-102 / FIND-022)', () => {
    const CARD_FIELD = /card|cvv|cvc|expir|security code/i;

    it('renders no card input fields anywhere on the page, even after Manage is clicked', async () => {
      mockStore.openBillingPortal = vi.fn().mockResolvedValue({ success: true });
      const { container } = await renderBillingPage();

      await fireEvent.click(screen.getByTestId('manage-billing-portal'));
      await flushPromises();
      await tick();

      const fields = Array.from(document.body.querySelectorAll('input, select, textarea'));
      const cardFields = fields.filter((el) => {
        const attrs = ['name', 'id', 'placeholder', 'autocomplete', 'aria-label', 'data-testid']
          .map((a) => el.getAttribute(a) ?? '')
          .join(' ');
        const label = el.id ? (document.querySelector(`label[for="${el.id}"]`)?.textContent ?? '') : '';
        return CARD_FIELD.test(attrs) || CARD_FIELD.test(label) || /^cc-/.test(el.getAttribute('autocomplete') ?? '');
      });
      expect(cardFields).toEqual([]);
      expect(container.querySelector('[data-testid="update-payment-modal"]')).toBeNull();
      expect(screen.queryByTestId('card-last4')).toBeNull();
    });

    it('Manage payment methods opens the Stripe portal through the store', async () => {
      mockStore.openBillingPortal = vi.fn().mockResolvedValue({ success: true });
      await renderBillingPage();

      const button = screen.getByTestId('manage-billing-portal');
      expect(button).toHaveTextContent('Manage payment methods');
      await fireEvent.click(button);

      expect(mockStore.openBillingPortal).toHaveBeenCalledTimes(1);
      expect(screen.queryByTestId('billing-portal-error')).toBeNull();
    });

    it('says the user has no billing account yet when the server answers NO_BILLING_ACCOUNT', async () => {
      mockStore.openBillingPortal = vi.fn().mockResolvedValue({
        success: false, error: 'x', code: 'NO_BILLING_ACCOUNT'
      });
      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('manage-billing-portal'));
      await flushPromises();

      expect(await screen.findByTestId('billing-portal-error')).toHaveTextContent(/don't have a billing account yet/i);
    });

    it('says billing is unavailable (nothing charged) on BILLING_UNAVAILABLE', async () => {
      mockStore.openBillingPortal = vi.fn().mockResolvedValue({
        success: false, error: 'x', code: 'BILLING_UNAVAILABLE'
      });
      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('manage-billing-portal'));
      await flushPromises();

      expect(await screen.findByTestId('billing-portal-error')).toHaveTextContent(/Nothing has been charged/);
    });

    it('shows the server message when Stripe refuses the portal', async () => {
      mockStore.openBillingPortal = vi.fn().mockResolvedValue({
        success: false, error: "We couldn't open the secure billing portal right now.", code: 'BILLING_PORTAL_FAILED'
      });
      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('manage-billing-portal'));
      await flushPromises();

      expect(await screen.findByTestId('billing-portal-error')).toHaveTextContent(/couldn't open the secure billing portal/);
    });

    it('asks a past-due user to update their card on Stripe', async () => {
      mockStore.pastDue = { planId: 'pro', status: 'past_due', graceEndsAt: '2026-10-05T00:00:00Z' } as any;
      await renderBillingPage();

      expect(screen.getByTestId('manage-billing-portal')).toHaveTextContent('Update card on Stripe');
      expect(screen.getByTestId('payment-method-portal-note')).toHaveTextContent(/last payment failed/i);
    });

    it('keeps the #payment-method anchor the past-due banner links to', async () => {
      const { container } = await renderBillingPage();

      expect(container.querySelector('#payment-method')).not.toBeNull();
    });
  });

  // Cancel Subscription Dialog

  describe('cancel subscription', () => {
    it('shows Cancel Subscription button when subscription exists and not canceling', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.isCanceling = false;

      await renderBillingPage();

      expect(screen.getByTestId('cancel-subscription')).toBeInTheDocument();
    });

    it('does not show Cancel Subscription button when no subscription', async () => {
      mockStore.currentSubscription = null;

      await renderBillingPage();

      expect(screen.queryByTestId('cancel-subscription')).not.toBeInTheDocument();
    });

    it('opens cancel dialog on button click', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.isCanceling = false;

      await renderBillingPage();

      const cancelBtn = screen.getByTestId('cancel-subscription');
      await fireEvent.click(cancelBtn);

      await waitFor(() => {
        expect(screen.getByTestId('cancellation-dialog')).toBeInTheDocument();
      });
    });

    it('cancel dialog contains retention offer', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.isCanceling = false;

      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('cancel-subscription'));

      await waitFor(() => {
        expect(screen.getByTestId('retention-offer')).toBeInTheDocument();
        expect(screen.getByTestId('accept-offer')).toBeInTheDocument();
      });
    });

    it('cancel dialog has reason textarea', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.isCanceling = false;

      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('cancel-subscription'));

      await waitFor(() => {
        const textarea = screen.getByPlaceholderText('Let us know how we can improve...');
        expect(textarea).toBeInTheDocument();
      });
    });

    it('calls store cancel on confirm cancel click', async () => {
      mockStore.currentSubscription = makeSubscription();
      mockStore.isCanceling = false;
      mockStore.cancel = vi.fn().mockResolvedValue({ success: true });

      await renderBillingPage();

      await fireEvent.click(screen.getByTestId('cancel-subscription'));

      await waitFor(() => {
        expect(screen.getByTestId('confirm-cancel')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByTestId('confirm-cancel'));

      await waitFor(() => {
        expect(mockStore.cancel).toHaveBeenCalledWith({
          reason: '',
          cancelImmediately: false
        });
      });
    });
  });

  // Refresh

  describe('refresh', () => {
    it('calls store refresh when Refresh button clicked', async () => {
      await renderBillingPage();

      const refreshBtn = screen.getByText('Refresh');
      await fireEvent.click(refreshBtn);

      await waitFor(() => {
        expect(mockStore.refresh).toHaveBeenCalled();
      });
    });

    it('shows success notification after refresh', async () => {
      mockStore.refresh = vi.fn().mockResolvedValue(undefined);

      await renderBillingPage();

      await fireEvent.click(screen.getByText('Refresh'));

      await waitFor(() => {
        expect(mockNotifications.add).toHaveBeenCalledWith(
          expect.objectContaining({
            type: 'success',
            title: 'Refreshed',
            message: 'Billing data has been refreshed.'
          })
        );
      });
    });
  });

  // Error States

  describe('error states', () => {
    it('shows error alert when subscription error exists', async () => {
      mockStore.errors.subscription = 'Failed to load subscription';

      await renderBillingPage();

      const errorAlert = screen.getByTestId('error-message');
      expect(errorAlert).toBeInTheDocument();
      expect(errorAlert).toHaveTextContent('Failed to load subscription');
    });

    it('does not show error alert when no errors', async () => {
      await renderBillingPage();

      expect(screen.queryByTestId('error-message')).not.toBeInTheDocument();
    });

    it('shows billing history error state', async () => {
      mockStore.errors.billingHistory = 'Unable to load billing history';
      mockStore.loading.billingHistory = false;

      await renderBillingPage();

      expect(screen.getByText('Unable to load billing history')).toBeInTheDocument();
    });
  });

  // Quick Actions & Navigation

  describe('quick actions', () => {
    it('renders View Available Plans button', async () => {
      await renderBillingPage();

      expect(screen.getByText('View Available Plans')).toBeInTheDocument();
    });

    it('renders the Stripe portal button', async () => {
      await renderBillingPage();

      expect(screen.getByTestId('manage-billing-portal')).toHaveTextContent('Manage payment methods');
    });

    it('renders help card with support email', async () => {
      await renderBillingPage();

      expect(screen.getByText('Need Help?')).toBeInTheDocument();
      expect(screen.getByText('support@sailnexus.com')).toBeInTheDocument();
    });
  });

  // localStorage Hydration Restore

  describe('localStorage hydration and restore', () => {
    it('restores hydrated subscription if API wipes it', async () => {
      localStorage.setItem('e2e_mode', '1');
      const userData = {
        subscription: { plan: 'Pro', status: 'active' }
      };
      localStorage.setItem('user_data', JSON.stringify(userData));

      // Simulate API wiping currentSubscription (fetchStatus sets it to null for free plan)
      mockStore.fetchStatus = vi.fn().mockImplementation(async () => {
        mockStore.currentSubscription = null;
      });

      await renderBillingPage();

      // The page's onMount snapshots hydrated data before API calls, and restores it afterward.
      // Since our mock fetchStatus sets currentSubscription=null, the restore logic should
      // kick in and set it back.
      await waitFor(() => {
        expect(mockStore.currentSubscription).not.toBeNull();
      });
    });
  });

  // S12 (FIND-105): an admin-granted plan is complimentary — shown as such, no Stripe actions.

  describe('complimentary plan (S12, FIND-105)', () => {
    function complimentaryPro() {
      mockStore.currentSubscription = makeSubscription({
        id: '42',
        amount: 0,
        complimentary: true
      });
      mockStore.currentPlan = makePlan();
      mockStore.isSubscribed = true;
    }

    it('reads "Complimentary" with the plan name and a $0 price', async () => {
      complimentaryPro();

      await renderBillingPage();

      expect(screen.getByTestId('subscription-status')).toHaveTextContent('Complimentary');
      expect(screen.getByTestId('current-plan-name')).toHaveTextContent('Pro');
      expect(screen.getByTestId('current-plan-price')).toHaveTextContent('$0');
      expect(screen.getByTestId('billing-period')).toHaveTextContent('complimentary');
      expect(screen.getByTestId('complimentary-plan-note')).toHaveTextContent('Nothing is billed');
    });

    it('hides every Stripe action: change plan, cancel, payment methods and the prorated note', async () => {
      complimentaryPro();

      await renderBillingPage();

      expect(screen.queryByTestId('change-plan-button')).not.toBeInTheDocument();
      expect(screen.queryByTestId('cancel-subscription')).not.toBeInTheDocument();
      expect(screen.queryByTestId('manage-billing-portal')).not.toBeInTheDocument();
      expect(screen.queryByTestId('prorated-info')).not.toBeInTheDocument();
      expect(screen.getByTestId('payment-method-complimentary-note')).toBeInTheDocument();
      expect(screen.getByTestId('view-paid-plans-button')).toBeInTheDocument();
    });

    it('a paid plan keeps its Stripe actions', async () => {
      mockStore.currentSubscription = makeSubscription({ complimentary: false });
      mockStore.currentPlan = makePlan();

      await renderBillingPage();

      expect(screen.getByTestId('subscription-status')).toHaveTextContent('Active');
      expect(screen.getByTestId('change-plan-button')).toBeInTheDocument();
      expect(screen.getByTestId('cancel-subscription')).toBeInTheDocument();
      expect(screen.getByTestId('manage-billing-portal')).toBeInTheDocument();
      expect(screen.queryByTestId('complimentary-plan-note')).not.toBeInTheDocument();
    });
  });
});
