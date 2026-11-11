/**
 * S03 (FIND-083) — an existing subscriber changes plan on the live subscription.
 *
 * Checkout/pricing route a 409 SUBSCRIPTION_EXISTS here as ?change_plan=<id>, and
 * the page's own upgrade path asks Checkout first and, on SUBSCRIPTION_EXISTS,
 * confirms and PUTs /api/subscription/update — never a second Checkout.
 *
 * Mock setup mirrors ./cancelFailure.characterization.test.ts (same page, same store shape).
 */
import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
import { render, screen, fireEvent, waitFor, cleanup } from '@testing-library/svelte';
import { tick } from 'svelte';

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

const mockReplaceState = vi.fn();
vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: mockReplaceState }));

let mockUrl = new URL('http://localhost/app/billing');
const mockPageStore = {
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
};
vi.mock('$app/stores', () => ({ page: mockPageStore }));

const defaultStore = () => ({
  plans: [] as unknown[],
  currentSubscription: null as Record<string, unknown> | null,
  usage: null as unknown,
  billingHistory: [] as unknown[],
  currentPlan: undefined as unknown,
  upcomingBilling: null as unknown,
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

vi.mock('$lib/types/subscription', () => ({
  formatPrice: (price: number) => `$${price.toFixed(2)}`,
  isUnlimited: (limit: number) => limit === -1,
  formatLimit: (limit: number) => (limit === -1 ? 'Unlimited' : String(limit)),
  isSubscriptionLimitError: () => false
}));

const mockPut = vi.fn();
vi.mock('$lib/services/apiService', () => {
  const api = { put: (...args: unknown[]) => mockPut(...args), get: vi.fn(), post: vi.fn() };
  return { default: api, apiService: api };
});

function makeSubscription() {
  return {
    id: 'sub_pro_s03',
    planId: 'pro',
    status: 'active',
    currentPeriodStart: '2026-01-01T00:00:00Z',
    currentPeriodEnd: '2026-02-01T00:00:00Z',
    amount: 29,
    currency: 'USD',
    isActive: true,
    cancelAtPeriodEnd: false
  };
}

const subscriptionExists = {
  success: false,
  error: 'You already have a pro subscription (active).',
  code: 'SUBSCRIPTION_EXISTS',
  existing: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
};

async function renderBillingPage() {
  const BillingPage = (await import('../+page.svelte')).default;
  const result = render(BillingPage);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

describe('Billing page plan change for an existing subscriber (S03, FIND-083)', () => {
  beforeEach(() => {
    mockStore = defaultStore();
    mockStore.currentSubscription = makeSubscription();
    mockUrl = new URL('http://localhost/app/billing');
    mockNotifications.add.mockReset();
    mockReplaceState.mockReset();
    mockPut.mockReset();
    localStorage.clear();
  });

  afterEach(async () => {
    cleanup();
    await new Promise<void>((resolve) => setTimeout(resolve, 50));
  });

  // The first mount in this worker pays the Vite transform of +page.svelte (~65s cold).
  it('opens the upgrade confirm from ?change_plan and PUTs the plan change on the live subscription', { timeout: 240000 }, async () => {
    mockUrl = new URL('http://localhost/app/billing?change_plan=enterprise');
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('upgrade-dialog')).toBeInTheDocument());
    expect(screen.getByTestId('upgrade-dialog').textContent).toContain('Enterprise');
    expect(mockReplaceState).toHaveBeenCalledWith(expect.not.stringContaining('change_plan'), {});
    expect(mockStore.createCheckoutSession).not.toHaveBeenCalled();

    await fireEvent.click(screen.getByTestId('confirm-upgrade'));

    await waitFor(() => {
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'enterprise' });
      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Plan Changed' })
      );
    });
    expect(mockStore.fetchStatus).toHaveBeenCalled();
  });

  it('an upgrade picked in Change Plan that Checkout answers SUBSCRIPTION_EXISTS is confirmed and PUT, not sent to /checkout', { timeout: 240000 }, async () => {
    mockStore.createCheckoutSession = vi.fn().mockResolvedValue(subscriptionExists);
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();
    await fireEvent.click(screen.getAllByTestId('change-plan-button')[0]);
    await waitFor(() => expect(screen.getByTestId('plan-option-enterprise')).toBeInTheDocument());
    await fireEvent.click(screen.getByTestId('plan-option-enterprise'));

    await waitFor(() => expect(screen.getByTestId('upgrade-dialog')).toBeInTheDocument());
    expect(mockStore.createCheckoutSession).toHaveBeenCalledWith('enterprise');
    expect(window.location.href).not.toContain('/checkout');

    await fireEvent.click(screen.getByTestId('confirm-upgrade'));
    await waitFor(() => expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'enterprise' }));
  });

  it('a failed plan change surfaces the server error and no success toast', { timeout: 240000 }, async () => {
    mockUrl = new URL('http://localhost/app/billing?change_plan=enterprise');
    mockPut.mockResolvedValue({ success: false, data: { success: false, errorMessage: 'Your card was declined.' } });

    await renderBillingPage();
    await waitFor(() => expect(screen.getByTestId('confirm-upgrade')).toBeInTheDocument());
    await fireEvent.click(screen.getByTestId('confirm-upgrade'));

    await waitFor(() => {
      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Plan Change Failed', message: 'Your card was declined.' })
      );
    });
    expect(mockNotifications.add).not.toHaveBeenCalledWith(expect.objectContaining({ type: 'success' }));
  });

  it('a ?change_plan for a lower tier opens the downgrade confirm instead', { timeout: 240000 }, async () => {
    mockUrl = new URL('http://localhost/app/billing?change_plan=free');

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('downgrade-dialog')).toBeInTheDocument());
    expect(screen.queryByTestId('upgrade-dialog')).not.toBeInTheDocument();
  });

  // S05 review: the interval picked on pricing/checkout survives the SUBSCRIPTION_EXISTS hand-off.
  const catalogPlans = [
    { id: 'free', name: 'Free', price: 0, annualPrice: null },
    { id: 'basic', name: 'Basic', price: 9, annualPrice: 90 },
    { id: 'pro', name: 'Pro', price: 29, annualPrice: 290 },
    { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 }
  ];

  it('?change_plan with billing=annual quotes the annual price and PUTs annualBilling', { timeout: 240000 }, async () => {
    mockStore.plans = catalogPlans;
    mockUrl = new URL('http://localhost/app/billing?change_plan=enterprise&billing=annual');
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('upgrade-dialog')).toBeInTheDocument());
    expect(screen.getByTestId('upgrade-dialog').textContent).toContain('$990/yr');
    expect(mockReplaceState).toHaveBeenCalledWith(expect.not.stringContaining('billing='), {});

    await fireEvent.click(screen.getByTestId('confirm-upgrade'));
    await waitFor(() =>
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'enterprise', annualBilling: true })
    );
  });

  it('same plan on the other interval (Pro monthly -> Pro annual) opens the change confirm', { timeout: 240000 }, async () => {
    mockStore.plans = catalogPlans;
    mockUrl = new URL('http://localhost/app/billing?change_plan=pro&billing=annual');
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('upgrade-dialog')).toBeInTheDocument());
    expect(screen.getByTestId('upgrade-dialog').textContent).toContain('$290/yr');
    await fireEvent.click(screen.getByTestId('confirm-upgrade'));
    await waitFor(() =>
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'pro', annualBilling: true })
    );
  });

  it('an annual subscriber downgrading to Free is not asked to bill Free annually', { timeout: 240000 }, async () => {
    mockStore.plans = catalogPlans;
    mockStore.currentSubscription = { ...makeSubscription(), interval: 'year', amount: 290 };
    mockUrl = new URL('http://localhost/app/billing?change_plan=free&billing=annual');
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('downgrade-dialog')).toBeInTheDocument());
    await fireEvent.click(screen.getByTestId('confirm-downgrade'));
    await waitFor(() =>
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'free', annualBilling: false })
    );
  });
});

// S10 (FIND-103): a downgrade waits for the end of the paid period. The page names the
// real date the server scheduled, keeps the paid plan until then, and can undo it.
describe('Billing page downgrade at period end (S10, FIND-103)', () => {
  const pending = {
    pendingPlanId: 'basic',
    pendingInterval: 'month',
    pendingChangeAt: '2026-02-15T12:00:00Z'
  };

  beforeEach(() => {
    mockStore = defaultStore();
    mockStore.currentSubscription = makeSubscription();
    mockUrl = new URL('http://localhost/app/billing');
    mockNotifications.add.mockReset();
    mockReplaceState.mockReset();
    mockPut.mockReset();
    localStorage.clear();
  });

  afterEach(async () => {
    cleanup();
    await new Promise<void>((resolve) => setTimeout(resolve, 50));
  });

  it('a confirmed downgrade toasts the date the server scheduled and the plan kept until then', { timeout: 240000 }, async () => {
    // Basic is sold by the server's catalog (the page's built-in list has no Basic).
    mockStore.plans = [
      { id: 'free', name: 'Free', price: 0, annualPrice: null },
      { id: 'basic', name: 'Basic', price: 9, annualPrice: 90 },
      { id: 'pro', name: 'Pro', price: 29, annualPrice: 290 },
      { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 }
    ];
    mockUrl = new URL('http://localhost/app/billing?change_plan=basic');
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();
    await waitFor(() => expect(screen.getByTestId('downgrade-dialog')).toBeInTheDocument());
    // The server answers the refresh with the plan still Pro and the downgrade pending.
    mockStore.fetchStatus = vi.fn().mockImplementation(async () => {
      mockStore.currentSubscription = { ...makeSubscription(), ...pending };
    });

    await fireEvent.click(screen.getByTestId('confirm-downgrade'));

    await waitFor(() => {
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'basic' });
      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'success',
          title: 'Downgrade Scheduled',
          message: 'Your plan changes to Basic on February 15, 2026. You keep Pro until then.'
        })
      );
    });
  });

  it('the current plan card names the pending change and Keep Pro undoes it', { timeout: 240000 }, async () => {
    mockStore.currentSubscription = { ...makeSubscription(), ...pending };
    mockStore.currentPlan = { id: 'pro', name: 'Pro', description: 'Pro', price: 29, currency: 'USD', interval: 'month', features: [] };
    mockPut.mockResolvedValue({ success: true, data: { success: true } });

    await renderBillingPage();

    const notice = await screen.findByTestId('pending-plan-change');
    expect(notice.textContent).toContain('Changes to Basic');
    expect(notice.textContent).toContain('February 15, 2026');
    expect(notice.textContent).toContain('You keep Pro until then');

    await fireEvent.click(screen.getByTestId('keep-plan-button'));

    await waitFor(() => {
      expect(mockPut).toHaveBeenCalledWith('/api/subscription/update', { newPlanId: 'pro' });
      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Plan Kept' })
      );
    });
    expect(mockStore.fetchStatus).toHaveBeenCalled();
  });

  it('no pending notice without a pending change', { timeout: 240000 }, async () => {
    await renderBillingPage();
    expect(screen.queryByTestId('pending-plan-change')).not.toBeInTheDocument();
  });

  it('annual -> monthly on the same plan opens the downgrade confirm (it waits for the paid year)', { timeout: 240000 }, async () => {
    mockStore.plans = [
      { id: 'free', name: 'Free', price: 0, annualPrice: null },
      { id: 'basic', name: 'Basic', price: 9, annualPrice: 90 },
      { id: 'pro', name: 'Pro', price: 29, annualPrice: 290 },
      { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 }
    ];
    mockStore.currentSubscription = { ...makeSubscription(), interval: 'year', amount: 290 };
    mockUrl = new URL('http://localhost/app/billing?change_plan=pro&billing=monthly');

    await renderBillingPage();

    await waitFor(() => expect(screen.getByTestId('downgrade-dialog')).toBeInTheDocument());
    expect(screen.queryByTestId('upgrade-dialog')).not.toBeInTheDocument();
  });
});
