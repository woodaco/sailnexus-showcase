/**
 * S11 (FIND-100 / NEW-F6-05) — a failed cancel never looks cancelled.
 *
 * subscriptionStore.cancel owns the outcome toast (success or error) and the
 * server-confirmed subscription state. The page adds nothing of its own:
 *  - failure: exactly one error toast (the store's), the dialog stays open, and
 *    the plan card and store subscription are unchanged;
 *  - success: exactly one success toast, the dialog closes, and the subscription
 *    is cancelAtPeriodEnd.
 *
 * The mocked store's cancel emulates the real store's contract (see the S11
 * cases in subscriptionStore.test.ts, which pin that contract on the real store).
 * Mock setup mirrors ./page.test.ts (same page, same store shape).
 */
import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
import { render, screen, fireEvent, waitFor, cleanup } from '@testing-library/svelte';
import { tick } from 'svelte';

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

const mockReplaceState = vi.fn();
vi.mock('$app/navigation', () => ({ goto: vi.fn(), replaceState: mockReplaceState }));

const mockUrl = new URL('http://localhost/app/billing');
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

function makeSubscription() {
  return {
    id: 'sub_pro_w3',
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

async function renderBillingPage() {
  const BillingPage = (await import('../+page.svelte')).default;
  const result = render(BillingPage);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

describe('Billing page cancel failure (FIND-100 characterization)', () => {
  beforeEach(() => {
    mockStore = defaultStore();
    mockNotifications.add.mockReset();
    mockReplaceState.mockReset();
    localStorage.clear();
  });

  // The confirm dialog's bits-ui body-scroll-lock restores the body style on a
  // 24 ms timer scheduled when it is destroyed. This file has one test, so the
  // worker tore down happy-dom before that timer fired and it threw
  // "document is not defined" as an unhandled error, failing the whole run.
  // Unmount here and let the component's own cleanup run while document exists.
  afterEach(async () => {
    cleanup();
    await new Promise<void>((resolve) => setTimeout(resolve, 50));
  });

  async function openAndConfirmCancel() {
    await fireEvent.click(screen.getByTestId('cancel-subscription'));
    await waitFor(() => {
      expect(screen.getByTestId('confirm-cancel')).toBeInTheDocument();
    });
    await fireEvent.click(screen.getByTestId('confirm-cancel'));
    await waitFor(() => expect(mockStore.cancel).toHaveBeenCalledTimes(1));
    await flushPromises();
    await tick();
  }

  // This file mounts the page in its own worker, so its first test pays the Vite transform of +page.svelte and
  // its component tree (~65s measured on first run) inside the test body.
  it('failure: one error toast, dialog stays open, plan card and subscription unchanged', { timeout: 240000 }, async () => {
    const before = makeSubscription();
    mockStore.currentSubscription = { ...before };
    mockStore.cancel = vi.fn().mockImplementation(async () => {
      mockNotifications.add({ type: 'error', title: 'Cancellation Failed', message: 'Stripe unavailable', duration: 5000 });
      return { success: false, error: 'Stripe unavailable' };
    });

    await renderBillingPage();
    await openAndConfirmCancel();

    expect(mockNotifications.add).toHaveBeenCalledTimes(1);
    expect(mockNotifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error' }));
    expect(mockNotifications.add).not.toHaveBeenCalledWith(expect.objectContaining({ title: 'Subscription Cancelled' }));

    expect(mockStore.currentSubscription).toEqual(before);
    expect(screen.getByTestId('cancellation-dialog')).toBeInTheDocument();
    expect(screen.getByTestId('confirm-cancel')).not.toBeDisabled();
    expect(screen.queryByTestId('reactivate-button')).not.toBeInTheDocument();
    expect(screen.queryByText(/Your subscription will end on/)).not.toBeInTheDocument();
  });

  it('success: one success toast, dialog closes, subscription is cancelAtPeriodEnd', { timeout: 240000 }, async () => {
    mockStore.currentSubscription = makeSubscription();
    mockStore.cancel = vi.fn().mockImplementation(async () => {
      // The real store re-reads status and reflects the server-confirmed cancel.
      mockStore.currentSubscription = { ...mockStore.currentSubscription!, cancelAtPeriodEnd: true };
      mockStore.isCanceling = true;
      mockNotifications.add({ type: 'info', title: 'Subscription Canceled', message: 'Your subscription will end on 2/1/2026.', duration: 5000 });
      return { success: true, result: { success: true, serviceEndDate: '2026-02-01T00:00:00Z' } };
    });

    await renderBillingPage();
    await openAndConfirmCancel();

    expect(mockStore.cancel).toHaveBeenCalledWith({ reason: '', cancelImmediately: false });
    expect(mockNotifications.add).toHaveBeenCalledTimes(1);
    expect(mockNotifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'info', title: 'Subscription Canceled' }));
    expect(mockStore.currentSubscription?.cancelAtPeriodEnd).toBe(true);
    await waitFor(() => {
      expect(screen.queryByTestId('cancellation-dialog')).not.toBeInTheDocument();
    });
  });
});
