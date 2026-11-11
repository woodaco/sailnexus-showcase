import { subscriptionStore } from '../subscriptionStore.svelte';
import { apiService } from '$lib/services/apiService';
import { notifications } from '$lib/stores/toastStore.svelte';
import { authStore } from '$lib/stores/authStore.svelte';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn()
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

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    user: null,
    isAuthenticated: false,
    isAdmin: vi.fn().mockReturnValue(false),
    hasAnyRole: vi.fn().mockReturnValue(false)
  }
}));

// Helper factories
function makePlan(overrides: Partial<Record<string, unknown>> = {}) {
  return {
    id: 'basic',
    name: 'Basic',
    description: 'Basic plan',
    price: 9.99,
    currency: 'USD',
    interval: 'month',
    features: ['feature1', 'feature2'],
    maxFavorites: 50,
    maxAlerts: 10,
    maxSavedSearches: 5,
    canUseAI: false,
    canUseSMS: false,
    canExportCSV: true,
    canExportExcelPdf: false,
    canCreateScrapers: false,
    canAccessAPI: false,
    isPopular: false,
    trialPeriodDays: 0,
    setupFee: 0,
    ...overrides
  };
}

function makeUsage(overrides: Partial<Record<string, unknown>> = {}) {
  return {
    planName: 'Basic',
    favoritesUsed: 5,
    maxFavorites: 50,
    alertsUsed: 2,
    maxAlerts: 10,
    savedSearchesUsed: 1,
    maxSavedSearches: 5,
    canUseAI: false,
    canUseSMS: false,
    canExportCSV: true,
    canExportExcelPdf: false,
    canCreateScrapers: false,
    canAccessAPI: false,
    periodStart: '2025-01-01',
    periodEnd: '2025-02-01',
    usagePercentage: 10,
    ...overrides
  };
}

describe('subscriptionStore', () => {
  beforeEach(() => {
    subscriptionStore.reset();
    vi.mocked(authStore.isAdmin).mockReturnValue(false);
  });

  // Initial state
  describe('initial state', () => {
    it('has empty plans array', () => {
      expect(subscriptionStore.plans).toEqual([]);
    });

    it('has null currentSubscription', () => {
      expect(subscriptionStore.currentSubscription).toBeNull();
    });

    it('has null usage', () => {
      expect(subscriptionStore.usage).toBeNull();
    });

    it('has empty billingHistory array', () => {
      expect(subscriptionStore.billingHistory).toEqual([]);
    });

    it('has null upcomingBilling', () => {
      expect(subscriptionStore.upcomingBilling).toBeNull();
    });

    it('keeps no card data (S09: cards live on the Stripe portal)', () => {
      expect('paymentMethods' in subscriptionStore).toBe(false);
      expect('fetchPaymentMethods' in subscriptionStore).toBe(false);
      expect('createSetupIntent' in subscriptionStore).toBe(false);
    });

    it('has all loading flags set to false', () => {
      const loading = subscriptionStore.loading;
      expect(loading.plans).toBe(false);
      expect(loading.subscription).toBe(false);
      expect(loading.usage).toBe(false);
      expect(loading.billingHistory).toBe(false);
      expect(loading.upcomingBilling).toBe(false);
      expect(loading.subscribe).toBe(false);
      expect(loading.cancel).toBe(false);
      expect(loading.update).toBe(false);
      expect(loading.portal).toBe(false);
      expect(loading.checkout).toBe(false);
    });

    it('has all error states set to null', () => {
      const errors = subscriptionStore.errors;
      expect(errors.plans).toBeNull();
      expect(errors.subscription).toBeNull();
      expect(errors.usage).toBeNull();
      expect(errors.billingHistory).toBeNull();
      expect(errors.subscribe).toBeNull();
      expect(errors.cancel).toBeNull();
      expect(errors.update).toBeNull();
      expect(errors.portal).toBeNull();
      expect(errors.checkout).toBeNull();
    });

    it('has limitError not visible', () => {
      expect(subscriptionStore.limitError.visible).toBe(false);
    });
  });

  // Computed properties
  describe('computed properties', () => {
    it('isSubscribed returns false when no subscription', () => {
      expect(subscriptionStore.isSubscribed).toBe(false);
    });

    it('isSubscribed returns true when subscription is active', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isSubscribed).toBe(true);
    });

    it('currentPlan returns free plan when no subscription', () => {
      subscriptionStore.plans = [makePlan({ id: 'free', name: 'Free' }) as any];
      expect(subscriptionStore.currentPlan?.id).toBe('free');
    });

    it('currentPlan returns matching plan when subscribed', () => {
      subscriptionStore.plans = [
        makePlan({ id: 'free', name: 'Free' }) as any,
        makePlan({ id: 'pro', name: 'Pro' }) as any
      ];
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'pro', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.currentPlan?.id).toBe('pro');
    });

    it('isPremium returns true for admin users', () => {
      vi.mocked(authStore.isAdmin).mockReturnValue(true);
      expect(subscriptionStore.isPremium).toBe(true);
    });

    it('isPremium returns true for basic plan', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isPremium).toBe(true);
    });

    it('isPremium returns false without subscription and non-admin', () => {
      expect(subscriptionStore.isPremium).toBe(false);
    });

    it('isPro returns true for pro plan', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'pro', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isPro).toBe(true);
    });

    it('isPro returns false for basic plan', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isPro).toBe(false);
    });

    it('isEnterprise returns true for enterprise plan', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'enterprise', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isEnterprise).toBe(true);
    });

    it('isCanceling returns true when cancelAtPeriodEnd is true', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: true
      };
      expect(subscriptionStore.isCanceling).toBe(true);
    });

    it('isTrialing returns true when status is trialing', () => {
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'trialing',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.isTrialing).toBe(true);
    });

    it('daysUntilRenewal returns 0 when no subscription', () => {
      expect(subscriptionStore.daysUntilRenewal).toBe(0);
    });

    it('daysUntilRenewal calculates days from now to period end', () => {
      const now = new Date('2026-10-22T12:00:00Z');
      vi.useFakeTimers({ now });
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'basic', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '2026-11-01T12:00:00.000Z',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      expect(subscriptionStore.daysUntilRenewal).toBe(10);
      vi.useRealTimers();
    });
  });

  // fetchPlans
  describe('fetchPlans', () => {
    it('sets plans on success', async () => {
      const plans = [makePlan({ id: 'free' }), makePlan({ id: 'basic' })];
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: plans });

      await subscriptionStore.fetchPlans();

      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/plans');
      expect(subscriptionStore.plans).toEqual(plans);
      expect(subscriptionStore.loading.plans).toBe(false);
      expect(subscriptionStore.errors.plans).toBeNull();
    });

    it('sets error on API failure response', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Not authorized' });

      await subscriptionStore.fetchPlans();

      expect(subscriptionStore.plans).toEqual([]);
      expect(subscriptionStore.errors.plans).toBe('Not authorized');
      expect(subscriptionStore.loading.plans).toBe(false);
    });

    it('sets default error message when no error provided', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false });

      await subscriptionStore.fetchPlans();

      expect(subscriptionStore.errors.plans).toBe('Failed to load subscription plans');
    });

    it('handles thrown exceptions', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('Network failure'));

      await subscriptionStore.fetchPlans();

      expect(subscriptionStore.errors.plans).toBe('Network failure');
      expect(subscriptionStore.loading.plans).toBe(false);
    });

    it('handles non-Error thrown values', async () => {
      vi.mocked(apiService.get).mockRejectedValue('unexpected');

      await subscriptionStore.fetchPlans();

      expect(subscriptionStore.errors.plans).toBe('Unknown error');
    });
  });

  // fetchStatus
  describe('fetchStatus', () => {
    it('sets subscription for non-free plan', async () => {
      vi.mocked(apiService.get).mockResolvedValue({
        success: true,
        data: { plan: 'pro', status: 'active', renewsOn: '2025-03-01', features: ['ai'] }
      });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.currentSubscription).not.toBeNull();
      expect(subscriptionStore.currentSubscription!.planId).toBe('pro');
      expect(subscriptionStore.currentSubscription!.isActive).toBe(true);
      expect(subscriptionStore.loading.subscription).toBe(false);
    });

    // S08 (FIND-101): a failed renewal is visible — inside grace and past it.
    it('exposes a past-due notice while a payment is owed, keeping the plan inside grace', async () => {
      vi.mocked(apiService.get).mockResolvedValue({
        success: true,
        data: {
          plan: 'pro', status: 'past_due', features: [], isActive: true,
          pastDue: true, pastDueStatus: 'past_due', pastDuePlan: 'pro', graceEndsAt: '2030-01-08T12:00:00.0000000Z'
        }
      });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.currentSubscription!.planId).toBe('pro');
      expect(subscriptionStore.pastDue).toEqual({
        planId: 'pro', status: 'past_due', graceEndsAt: '2030-01-08T12:00:00.0000000Z'
      });
    });

    it('keeps the past-due notice once grace has ended and the plan reads free', async () => {
      vi.mocked(apiService.get).mockResolvedValue({
        success: true,
        data: {
          plan: 'free', status: 'active', features: [],
          pastDue: true, pastDueStatus: 'unpaid', pastDuePlan: 'pro', graceEndsAt: '2020-01-08T12:00:00Z'
        }
      });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.currentSubscription).toBeNull();
      expect(subscriptionStore.pastDue).toEqual({ planId: 'pro', status: 'unpaid', graceEndsAt: '2020-01-08T12:00:00Z' });
    });

    it('clears the past-due notice once the payment is collected', async () => {
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'pro', status: 'past_due', features: [], pastDue: true, pastDueStatus: 'past_due', pastDuePlan: 'pro', graceEndsAt: '2030-01-08T12:00:00Z' }
      });
      await subscriptionStore.fetchStatus();
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'pro', status: 'active', features: [], pastDue: false }
      });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.pastDue).toBeNull();
    });

    it('sets currentSubscription to null for free plan', async () => {
      vi.mocked(apiService.get).mockResolvedValue({
        success: true,
        data: { plan: 'free', status: 'active', features: [] }
      });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.currentSubscription).toBeNull();
    });

    it('sets error on failure response', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Unauthorized' });

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.errors.subscription).toBe('Unauthorized');
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('Timeout'));

      await subscriptionStore.fetchStatus();

      expect(subscriptionStore.errors.subscription).toBe('Timeout');
      expect(subscriptionStore.loading.subscription).toBe(false);
    });
  });

  // fetchUsage
  describe('fetchUsage', () => {
    it('sets usage on success', async () => {
      const usage = makeUsage();
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: usage });

      await subscriptionStore.fetchUsage();

      expect(subscriptionStore.usage).toEqual(usage);
      expect(subscriptionStore.loading.usage).toBe(false);
    });

    it('sets error on failure', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Error' });

      await subscriptionStore.fetchUsage();

      expect(subscriptionStore.errors.usage).toBe('Error');
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('Fail'));

      await subscriptionStore.fetchUsage();

      expect(subscriptionStore.errors.usage).toBe('Fail');
      expect(subscriptionStore.loading.usage).toBe(false);
    });
  });

  // fetchBillingHistory
  describe('fetchBillingHistory', () => {
    it('sets billingHistory on success', async () => {
      const items = [{ id: 'inv-1', date: '2025-01-01', amount: 9.99 }];
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: items });

      await subscriptionStore.fetchBillingHistory();

      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/billing-history?page=1&pageSize=20');
      expect(subscriptionStore.billingHistory).toEqual(items);
      expect(subscriptionStore.loading.billingHistory).toBe(false);
    });

    it('passes custom page and pageSize', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: [] });

      await subscriptionStore.fetchBillingHistory(3, 10);

      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/billing-history?page=3&pageSize=10');
    });

    it('sets error on failure', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false });

      await subscriptionStore.fetchBillingHistory();

      expect(subscriptionStore.errors.billingHistory).toBe('Failed to load billing history');
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.get).mockRejectedValue(new Error('Network error'));

      await subscriptionStore.fetchBillingHistory();

      expect(subscriptionStore.errors.billingHistory).toBe('Network error');
      expect(subscriptionStore.loading.billingHistory).toBe(false);
    });
  });

  // fetchUpcomingBilling
  describe('fetchUpcomingBilling', () => {
    it('sets upcomingBilling on success', async () => {
      const billing = { nextBillingDate: '2025-02-01', amount: 9.99 };
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: billing });

      await subscriptionStore.fetchUpcomingBilling();

      expect(subscriptionStore.upcomingBilling).toEqual(billing);
      expect(subscriptionStore.loading.upcomingBilling).toBe(false);
    });

    it('sets error on failure', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Fail' });

      await subscriptionStore.fetchUpcomingBilling();

      expect(subscriptionStore.errors.upcomingBilling).toBe('Fail');
    });
  });

  // openBillingPortal (S09, FIND-102 / FIND-022)
  describe('openBillingPortal', () => {
    it('asks for a portal session returning to /app/billing and sends the browser to Stripe', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { url: 'https://billing.stripe.com/p/session/bps_1' }
      });
      const navigate = vi.fn();

      const result = await subscriptionStore.openBillingPortal(navigate);

      expect(result.success).toBe(true);
      expect(apiService.post).toHaveBeenCalledWith(
        '/api/billing/portal-session',
        { returnUrl: `${window.location.origin}/app/billing` },
        { silent: true }
      );
      expect(navigate).toHaveBeenCalledWith('https://billing.stripe.com/p/session/bps_1');
      expect(subscriptionStore.loading.portal).toBe(false);
    });

    it('returns the envelope code and does not navigate when the user has no billing account', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        error: 'No billing account',
        errorDetails: { code: 'NO_BILLING_ACCOUNT', message: 'No billing account' }
      });
      const navigate = vi.fn();

      const result = await subscriptionStore.openBillingPortal(navigate);

      expect(result).toEqual({ success: false, error: 'No billing account', code: 'NO_BILLING_ACCOUNT' });
      expect(navigate).not.toHaveBeenCalled();
      expect(subscriptionStore.errors.portal).toBe('No billing account');
    });

    it('handles a thrown exception', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Connection refused'));
      const navigate = vi.fn();

      const result = await subscriptionStore.openBillingPortal(navigate);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Connection refused');
      expect(navigate).not.toHaveBeenCalled();
      expect(subscriptionStore.loading.portal).toBe(false);
    });
  });

  // createCheckoutSession
  describe('createCheckoutSession', () => {
    it('returns checkout URL on success', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { sessionId: 'cs_123', url: 'https://checkout.stripe.com/session' }
      });

      const result = await subscriptionStore.createCheckoutSession('pro');

      expect(result.success).toBe(true);
      expect(result.url).toBe('https://checkout.stripe.com/session');
      expect(subscriptionStore.loading.checkout).toBe(false);
    });

    it('S05: sends the chosen interval, monthly by default', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { sessionId: 'cs_123', url: 'https://checkout.stripe.com/session' }
      });

      await subscriptionStore.createCheckoutSession('pro', 'year');
      await subscriptionStore.createCheckoutSession('basic');

      expect(apiService.post).toHaveBeenNthCalledWith(
        1,
        '/api/subscription/create-checkout-session',
        expect.objectContaining({ planId: 'pro', interval: 'year' }),
        { silent: true }
      );
      expect(apiService.post).toHaveBeenNthCalledWith(
        2,
        '/api/subscription/create-checkout-session',
        expect.objectContaining({ planId: 'basic', interval: 'month' }),
        { silent: true }
      );
    });

    it('notifies on API failure', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'Invalid plan' });

      const result = await subscriptionStore.createCheckoutSession('invalid');

      expect(result.success).toBe(false);
      expect(result.error).toBe('Invalid plan');
      expect(subscriptionStore.errors.checkout).toBe('Invalid plan');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Checkout Error' })
      );
    });

    it('S03: answers SUBSCRIPTION_EXISTS without an error toast, refreshing the live subscription', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        statusCode: 409,
        error: 'You already have a pro subscription (active).',
        errorDetails: {
          code: 'SUBSCRIPTION_EXISTS',
          message: 'You already have a pro subscription (active).',
          details: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
        }
      });
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: { plan: 'pro', status: 'active', features: [] } });

      const result = await subscriptionStore.createCheckoutSession('enterprise');

      expect(result).toEqual({
        success: false,
        error: 'You already have a pro subscription (active).',
        code: 'SUBSCRIPTION_EXISTS',
        existing: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
      });
      expect(notifications.add).not.toHaveBeenCalled();
      expect(subscriptionStore.errors.checkout).toBeNull();
      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/status');
      expect(subscriptionStore.currentSubscription?.planId).toBe('pro');
      expect(apiService.post).toHaveBeenCalledWith(
        '/api/subscription/create-checkout-session',
        expect.objectContaining({ planId: 'enterprise' }),
        { silent: true }
      );
    });

    it('S06: answers BILLING_UNAVAILABLE with its code and no error toast', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        statusCode: 503,
        error: 'Billing is unavailable right now: payments are not configured on this server. Nothing has been charged.',
        errorDetails: {
          code: 'BILLING_UNAVAILABLE',
          message: 'Billing is unavailable right now: payments are not configured on this server. Nothing has been charged.'
        }
      });

      const result = await subscriptionStore.createCheckoutSession('pro');

      expect(result.success).toBe(false);
      expect(result.code).toBe('BILLING_UNAVAILABLE');
      expect(notifications.add).not.toHaveBeenCalled();
    });

    it('S06: a "not configured" message without the code still toasts (matched on code, not text)', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'Stripe not configured in test mode' });

      await subscriptionStore.createCheckoutSession('pro');

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Checkout Error' })
      );
    });

    it('passes other error codes through with the toast', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        error: 'Failed to create checkout session',
        errorDetails: { code: 'INTERNAL_ERROR', message: 'Failed to create checkout session' }
      });

      const result = await subscriptionStore.createCheckoutSession('pro');

      expect(result.code).toBe('INTERNAL_ERROR');
      expect(result.existing).toBeUndefined();
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Checkout Error' })
      );
    });

    it('notifies on thrown exception', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Timeout'));

      const result = await subscriptionStore.createCheckoutSession('pro');

      expect(result.success).toBe(false);
      expect(result.error).toBe('Timeout');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Checkout Error' })
      );
      expect(subscriptionStore.loading.checkout).toBe(false);
    });
  });

  // subscribe
  describe('subscribe', () => {
    const request = { planId: 'pro', paymentMethodId: 'pm_123' };

    it('subscribes successfully and refreshes status and usage', async () => {
      vi.mocked(apiService.post).mockResolvedValueOnce({
        success: true,
        data: { success: true, subscriptionId: 'sub_1' }
      });
      // fetchStatus call
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'pro', status: 'active', features: ['ai'] }
      });
      // fetchUsage call
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: makeUsage({ planName: 'Pro' })
      });

      const result = await subscriptionStore.subscribe(request);

      expect(result.success).toBe(true);
      expect(result.result?.success).toBe(true);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Subscription Active!' })
      );
      expect(subscriptionStore.loading.subscribe).toBe(false);
    });

    it('returns error when API response data indicates failure', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { success: false, errorMessage: 'Payment declined' }
      });

      const result = await subscriptionStore.subscribe(request);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Payment declined');
      expect(subscriptionStore.errors.subscribe).toBe('Payment declined');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Subscription Failed' })
      );
    });

    it('returns error on API response failure', async () => {
      vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'Server error' });

      const result = await subscriptionStore.subscribe(request);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Server error');
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Network down'));

      const result = await subscriptionStore.subscribe(request);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Network down');
      expect(subscriptionStore.errors.subscribe).toBe('Network down');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Subscription Error' })
      );
      expect(subscriptionStore.loading.subscribe).toBe(false);
    });
  });

  // cancel
  describe('cancel', () => {
    it('cancels subscription at period end by default', async () => {
      vi.mocked(apiService.post).mockResolvedValueOnce({
        success: true,
        data: { success: true, serviceEndDate: '2025-03-01T00:00:00Z', hasRefund: false, cancellationReason: '', accessUntilPeriodEnd: true }
      });
      // fetchStatus call
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'free', status: 'active', features: [] }
      });

      const result = await subscriptionStore.cancel();

      expect(result.success).toBe(true);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'info', title: 'Subscription Canceled' })
      );
      expect(subscriptionStore.loading.cancel).toBe(false);
    });

    it('cancels immediately when requested', async () => {
      vi.mocked(apiService.post).mockResolvedValueOnce({
        success: true,
        data: { success: true, hasRefund: false, cancellationReason: '', accessUntilPeriodEnd: false }
      });
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'free', status: 'active', features: [] }
      });

      const result = await subscriptionStore.cancel({ cancelImmediately: true });

      expect(result.success).toBe(true);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          message: 'Your subscription has been canceled.'
        })
      );
    });

    it('returns error on failure response data', async () => {
      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: { success: false, errorMessage: 'Active dispute', hasRefund: false, cancellationReason: '', accessUntilPeriodEnd: false }
      });

      const result = await subscriptionStore.cancel();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Active dispute');
      expect(subscriptionStore.errors.cancel).toBe('Active dispute');
    });

    // S11 (FIND-100): one toast per outcome, and a failure never touches the subscription.
    const activeSub = () => ({
      id: 'sub_1', planId: 'pro', status: 'active',
      currentPeriodStart: '2026-01-01T00:00:00Z', currentPeriodEnd: '2026-02-01T00:00:00Z',
      amount: 29, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
    });

    it('S11 success: exactly one success toast and the plan shows cancelAtPeriodEnd even if the status re-read lags', async () => {
      subscriptionStore.currentSubscription = activeSub();
      vi.mocked(notifications.add).mockClear();
      vi.mocked(apiService.post).mockResolvedValueOnce({
        success: true,
        data: { success: true, serviceEndDate: '2026-02-01T00:00:00Z', hasRefund: false, cancellationReason: '', accessUntilPeriodEnd: true }
      });
      // Status re-read still reports the renewing subscription (e.g. replica lag).
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'pro', status: 'active', features: [], id: 'sub_1', currentPeriodEnd: '2026-02-01T00:00:00Z', cancelAtPeriodEnd: false }
      });

      const result = await subscriptionStore.cancel({ reason: 'too pricey', cancelImmediately: false });

      expect(result.success).toBe(true);
      expect(notifications.add).toHaveBeenCalledTimes(1);
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'info', title: 'Subscription Canceled' }));
      expect(subscriptionStore.currentSubscription?.cancelAtPeriodEnd).toBe(true);
      expect(subscriptionStore.currentSubscription?.planId).toBe('pro');
    });

    it('S11 failure: exactly one error toast and the subscription is left exactly as it was', async () => {
      const before = activeSub();
      subscriptionStore.currentSubscription = { ...before };
      vi.mocked(notifications.add).mockClear();
      vi.mocked(apiService.get).mockClear();
      vi.mocked(apiService.post).mockResolvedValueOnce({ success: false, error: 'Stripe unavailable' });

      const result = await subscriptionStore.cancel({ cancelImmediately: false });

      expect(result).toEqual({ success: false, error: 'Stripe unavailable' });
      expect(notifications.add).toHaveBeenCalledTimes(1);
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error', title: 'Cancellation Failed' }));
      expect(subscriptionStore.currentSubscription).toEqual(before);
      expect(apiService.get).not.toHaveBeenCalled();
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.post).mockRejectedValue(new Error('Server error'));

      const result = await subscriptionStore.cancel();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Server error');
      expect(subscriptionStore.loading.cancel).toBe(false);
    });
  });

  // update
  describe('update', () => {
    const request = { newPlanId: 'enterprise' };

    it('updates subscription successfully', async () => {
      vi.mocked(apiService.put).mockResolvedValueOnce({
        success: true,
        data: { success: true, subscriptionId: 'sub_1' }
      });
      // fetchStatus
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: { plan: 'enterprise', status: 'active', features: ['all'] }
      });
      // fetchUsage
      vi.mocked(apiService.get).mockResolvedValueOnce({
        success: true,
        data: makeUsage({ planName: 'Enterprise' })
      });

      const result = await subscriptionStore.update(request);

      expect(result.success).toBe(true);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Subscription Updated' })
      );
      expect(subscriptionStore.loading.update).toBe(false);
    });

    it('returns error on failure response data', async () => {
      vi.mocked(apiService.put).mockResolvedValue({
        success: true,
        data: { success: false, errorMessage: 'Proration error' }
      });

      const result = await subscriptionStore.update(request);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Proration error');
      expect(subscriptionStore.errors.update).toBe('Proration error');
    });

    it('handles thrown exception', async () => {
      vi.mocked(apiService.put).mockRejectedValue(new Error('Server 500'));

      const result = await subscriptionStore.update(request);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Server 500');
      expect(subscriptionStore.errors.update).toBe('Server 500');
      expect(subscriptionStore.loading.update).toBe(false);
    });
  });

  // initialize / refresh
  describe('initialize and refresh', () => {
    it('calls fetchPlans, fetchStatus, and fetchUsage in parallel', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: [] });

      await subscriptionStore.initialize();

      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/plans');
      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/status');
      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/usage');
    });

    it('refresh delegates to initialize', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: true, data: [] });

      await subscriptionStore.refresh();

      // 3 calls: fetchPlans, fetchStatus, fetchUsage
      expect(apiService.get).toHaveBeenCalledTimes(3);
    });
  });

  // Limit error handling
  describe('limit error handling', () => {
    it('handleLimitError sets limitError state', () => {
      subscriptionStore.handleLimitError({
        success: false,
        error: 'subscription_limit_reached',
        data: {
          feature: 'alerts',
          currentUsage: 10,
          limit: 10,
          suggestedPlan: 'pro'
        }
      });

      expect(subscriptionStore.limitError.visible).toBe(true);
      expect(subscriptionStore.limitError.feature).toBe('alerts');
      expect(subscriptionStore.limitError.currentUsage).toBe(10);
      expect(subscriptionStore.limitError.limit).toBe(10);
      expect(subscriptionStore.limitError.suggestedPlan).toBe('pro');
      expect(subscriptionStore.limitError.suggestedPlanName).toBe('Pro');
    });

    it('handleLimitError uses suggestedPlanName from error data when provided', () => {
      subscriptionStore.handleLimitError({
        success: false,
        error: 'subscription_limit_reached',
        data: {
          feature: 'favorites',
          currentUsage: 50,
          limit: 50,
          suggestedPlan: 'enterprise',
          suggestedPlanName: 'Enterprise Plus'
        }
      });

      expect(subscriptionStore.limitError.suggestedPlanName).toBe('Enterprise Plus');
    });

    it('handleLimitError falls back to plan ID for unknown plans', () => {
      subscriptionStore.handleLimitError({
        success: false,
        error: 'subscription_limit_reached',
        data: {
          feature: 'test',
          currentUsage: 1,
          limit: 1,
          suggestedPlan: 'custom_plan'
        }
      });

      expect(subscriptionStore.limitError.suggestedPlanName).toBe('custom_plan');
    });

    it('dismissLimitError hides the error', () => {
      subscriptionStore.limitError.visible = true;
      subscriptionStore.dismissLimitError();
      expect(subscriptionStore.limitError.visible).toBe(false);
    });

    it('checkAndHandleLimitError returns true for limit errors', () => {
      const limitError = {
        success: false,
        error: 'subscription_limit_reached',
        data: { feature: 'alerts', currentUsage: 10, limit: 10, suggestedPlan: 'pro' }
      };

      const result = subscriptionStore.checkAndHandleLimitError(limitError);

      expect(result).toBe(true);
      expect(subscriptionStore.limitError.visible).toBe(true);
    });

    it('checkAndHandleLimitError returns false for non-limit errors', () => {
      const result = subscriptionStore.checkAndHandleLimitError({ success: false, error: 'other' });
      expect(result).toBe(false);
      expect(subscriptionStore.limitError.visible).toBe(false);
    });
  });

  // Utility methods
  describe('utility methods', () => {
    it('getPlanById returns matching plan', () => {
      subscriptionStore.plans = [makePlan({ id: 'pro', name: 'Pro' }) as any];
      expect(subscriptionStore.getPlanById('pro')?.name).toBe('Pro');
    });

    it('getPlanById returns undefined for non-existent plan', () => {
      subscriptionStore.plans = [makePlan({ id: 'free' }) as any];
      expect(subscriptionStore.getPlanById('enterprise')).toBeUndefined();
    });

    it('canUseFeature returns true for admins', () => {
      vi.mocked(authStore.isAdmin).mockReturnValue(true);
      expect(subscriptionStore.canUseFeature('anything')).toBe(true);
    });

    it('canUseFeature returns false when no plan', () => {
      expect(subscriptionStore.canUseFeature('feature1')).toBe(false);
    });

    it('canUseFeature checks plan features case-insensitively', () => {
      subscriptionStore.plans = [makePlan({ id: 'free', features: ['Advanced Search', 'CSV Export'] }) as any];
      // No subscription means currentPlan looks for 'free' plan
      expect(subscriptionStore.canUseFeature('advanced search')).toBe(true);
      expect(subscriptionStore.canUseFeature('csv')).toBe(true);
      expect(subscriptionStore.canUseFeature('nonexistent')).toBe(false);
    });

    it('hasReachedLimit returns false for admins', () => {
      vi.mocked(authStore.isAdmin).mockReturnValue(true);
      subscriptionStore.usage = makeUsage({ favoritesUsed: 50, maxFavorites: 50 }) as any;
      expect(subscriptionStore.hasReachedLimit('favorites')).toBe(false);
    });

    it('hasReachedLimit returns false when no usage', () => {
      expect(subscriptionStore.hasReachedLimit('favorites')).toBe(false);
    });

    it('hasReachedLimit returns true when limit reached', () => {
      subscriptionStore.usage = makeUsage({ favoritesUsed: 50, maxFavorites: 50 }) as any;
      expect(subscriptionStore.hasReachedLimit('favorites')).toBe(true);
    });

    it('hasReachedLimit returns false for unlimited (-1)', () => {
      subscriptionStore.usage = makeUsage({ favoritesUsed: 9999, maxFavorites: -1 }) as any;
      expect(subscriptionStore.hasReachedLimit('favorites')).toBe(false);
    });

    it('getUsagePercentage returns 0 when no usage', () => {
      expect(subscriptionStore.getUsagePercentage('favorites')).toBe(0);
    });

    it('getUsagePercentage calculates correct percentage', () => {
      subscriptionStore.usage = makeUsage({ favoritesUsed: 25, maxFavorites: 50 }) as any;
      expect(subscriptionStore.getUsagePercentage('favorites')).toBe(50);
    });

    it('getUsagePercentage returns 0 for unlimited limits', () => {
      subscriptionStore.usage = makeUsage({ alertsUsed: 100, maxAlerts: -1 }) as any;
      expect(subscriptionStore.getUsagePercentage('alerts')).toBe(0);
    });

    it('getUsagePercentage caps at 100', () => {
      subscriptionStore.usage = makeUsage({ savedSearchesUsed: 20, maxSavedSearches: 5 }) as any;
      expect(subscriptionStore.getUsagePercentage('savedSearches')).toBe(100);
    });
  });

  // clearErrors and reset
  describe('clearErrors and reset', () => {
    it('clearErrors resets all error states to null', () => {
      subscriptionStore.errors.plans = 'error1';
      subscriptionStore.errors.subscription = 'error2';
      subscriptionStore.errors.checkout = 'error3';

      subscriptionStore.clearErrors();

      expect(subscriptionStore.errors.plans).toBeNull();
      expect(subscriptionStore.errors.subscription).toBeNull();
      expect(subscriptionStore.errors.checkout).toBeNull();
    });

    it('reset restores all state to defaults', () => {
      subscriptionStore.plans = [makePlan() as any];
      subscriptionStore.currentSubscription = {
        id: '1', planId: 'pro', status: 'active',
        currentPeriodStart: '', currentPeriodEnd: '',
        amount: 10, currency: 'USD', isActive: true, cancelAtPeriodEnd: false
      };
      subscriptionStore.usage = makeUsage() as any;
      subscriptionStore.billingHistory = [{ id: '1' }] as any;
      subscriptionStore.limitError.visible = true;

      subscriptionStore.reset();

      expect(subscriptionStore.plans).toEqual([]);
      expect(subscriptionStore.currentSubscription).toBeNull();
      expect(subscriptionStore.usage).toBeNull();
      expect(subscriptionStore.billingHistory).toEqual([]);
      expect(subscriptionStore.upcomingBilling).toBeNull();
      expect(subscriptionStore.limitError.visible).toBe(false);
    });
  });
});
