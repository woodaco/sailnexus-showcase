/**
 * Svelte 5 runes-based store for subscription management.
 * Handles all subscription, billing, and payment-related state and API calls.
 *
 * Cross-route fetch dedupe (T-0382):
 *   plans/status/usage rarely change. We cache last-fetch timestamps and
 *   coalesce in-flight promises so navigating between authenticated routes
 *   does not re-fire `/api/subscription/*` on every page load. TTLs:
 *     - plans:  5 minutes (definitions change rarely)
 *     - status: 1 minute  (plan/cancellation flips need to surface)
 *     - usage:  1 minute  (counters move with user actions)
 *   Mutating actions (subscribe, cancel, update) invalidate the relevant
 *   slices so the next fetch is a real network call.
 */

const TTL_PLANS_MS = 5 * 60 * 1000;
const TTL_STATUS_MS = 60 * 1000;
const TTL_USAGE_MS = 60 * 1000;

import { apiService } from '../services/apiService';
import { LocalStorageKeys } from '../constants/localStorage';
import type {
  SubscriptionPlan,
  Subscription,
  UsageStatistics,
  BillingHistoryItem,
  SubscriptionResult,
  CancellationResult,
  UpcomingBilling,
  SubscribeRequest,
  CancelSubscriptionRequest,
  UpdateSubscriptionRequest,
  BillingPortalSession,
  CheckoutSessionResult,
  SubscriptionLimitError,
  BillingInterval,
  PastDueNotice
} from '../types/subscription';
import { isSubscriptionLimitError } from '../types/subscription';
import { SUBSCRIPTION_EXISTS } from '../utils/planChange';
import { BILLING_UNAVAILABLE } from '../utils/billingUnavailable';
import type { CheckoutSessionAttempt, SubscriptionExistsDetails } from '../utils/planChange';
import { notifications } from './toastStore.svelte';

import { authStore } from './authStore.svelte';
import {
  hasReachedLimit as svcHasReachedLimit,
  getUsagePercentage as svcGetUsagePercentage,
  normalizeSubscriptionStatus,
  daysUntilDate,
  PLAN_DISPLAY_NAMES,
  type LimitType,
} from '../services/subscriptionLimitService';

/**
 * State for tracking subscription limit errors and upgrade prompts.
 */
interface LimitErrorState {
  visible: boolean;
  feature: string;
  currentUsage: number;
  limit: number;
  suggestedPlan: string;
  suggestedPlanName: string;
}

/**
 * S08 (FIND-101): read the past-due fields of a /api/subscription/status answer.
 * Null unless the backend says a payment is owed on a past_due/unpaid subscription.
 */
export function toPastDueNotice(statusData: {
  pastDue?: boolean;
  pastDueStatus?: string | null;
  pastDuePlan?: string | null;
  graceEndsAt?: string | null;
}): PastDueNotice | null {
  if (!statusData.pastDue || !statusData.pastDuePlan) return null;
  const status = statusData.pastDueStatus === 'unpaid' ? 'unpaid' : 'past_due';
  return { planId: statusData.pastDuePlan, status, graceEndsAt: statusData.graceEndsAt ?? null };
}

/**
 * Subscription management store using Svelte 5 runes.
 */
class SubscriptionStore {
  // Reactive state
  plans = $state<SubscriptionPlan[]>([]);
  currentSubscription = $state<Subscription | null>(null);
  usage = $state<UsageStatistics | null>(null);
  billingHistory = $state<BillingHistoryItem[]>([]);
  upcomingBilling = $state<UpcomingBilling | null>(null);
  /** S08 (FIND-101): set while a renewal payment is owed; drives the app-shell banner. */
  pastDue = $state<PastDueNotice | null>(null);

  // Last-fetch wall-clock timestamps (ms since epoch) for TTL gating.
  // Zero means "never fetched". Not reactive — only consulted from store
  // methods, never read from templates.
  private lastFetched = {
    plans: 0,
    status: 0,
    usage: 0,
  };

  // In-flight fetch promises so concurrent callers share one network call.
  // Cleared in finally so the next post-TTL caller re-fires.
  private inFlight: {
    plans: Promise<void> | null;
    status: Promise<void> | null;
    usage: Promise<void> | null;
  } = {
    plans: null,
    status: null,
    usage: null,
  };

  limitError = $state<LimitErrorState>({
    visible: false,
    feature: '',
    currentUsage: 0,
    limit: 0,
    suggestedPlan: '',
    suggestedPlanName: ''
  });

  loading = $state({
    plans: false,
    subscription: false,
    usage: false,
    billingHistory: false,
    upcomingBilling: false,
    subscribe: false,
    cancel: false,
    update: false,
    portal: false,
    checkout: false
  });

  errors = $state({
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
  });

  get isSubscribed(): boolean {
    return this.currentSubscription?.isActive ?? false;
  }

  get currentPlan(): SubscriptionPlan | undefined {
    if (!this.currentSubscription) return this.plans.find(p => p.id === 'free');
    return this.plans.find(p => p.id === this.currentSubscription?.planId);
  }

  get isPremium(): boolean {
    // Admins and SuperAdmins have all premium features
    if (authStore.isAdmin()) return true;
    const planId = this.currentSubscription?.planId?.toLowerCase();
    return planId === 'admin' || planId === 'basic' || planId === 'pro' || planId === 'enterprise';
  }

  get isPro(): boolean {
    // Admins and SuperAdmins have all pro features
    if (authStore.isAdmin()) return true;
    const planId = this.currentSubscription?.planId?.toLowerCase();
    return planId === 'admin' || planId === 'pro' || planId === 'enterprise';
  }

  get isEnterprise(): boolean {
    // Admins and SuperAdmins have all enterprise features
    if (authStore.isAdmin()) return true;
    const planId = this.currentSubscription?.planId?.toLowerCase();
    return planId === 'admin' || planId === 'enterprise';
  }

  get isCanceling(): boolean {
    return this.currentSubscription?.cancelAtPeriodEnd ?? false;
  }

  get isTrialing(): boolean {
    return this.currentSubscription?.status === 'trialing';
  }

  get daysUntilRenewal(): number {
    return daysUntilDate(this.currentSubscription?.currentPeriodEnd);
  }


  /**
   * Fetch all available subscription plans from the backend catalog.
   * W3-4: the SPA no longer ships hardcoded defaults, so this is the only
   * way the pricing page gets plan data. Errors surface in
   * <see cref="errors.plans"/>; the template renders an error state when
   * the fetch fails and the local cache is empty.
   */
  async fetchPlans(): Promise<void> {
    this.loading.plans = true;
    this.errors.plans = null;

    try {
      const response = await apiService.get<SubscriptionPlan[]>('/api/subscription/plans');

      if (response.success && response.data && Array.isArray(response.data)) {
        this.plans = response.data;
      } else {
        this.errors.plans = response.error || 'Failed to load subscription plans';
      }
    } catch (error) {
      this.errors.plans = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.plans = false;
    }
  }

  /**
   * Fetch current user's subscription status.
   *
   * S07 (FIND-108): this is THE refresh path for the user's plan. A successful
   * answer updates both this store's `currentSubscription` and
   * `authStore.user.subscription` (persisted to localStorage), so the plan the
   * header, feature gates and `authStore.isPro` read is never a login-time
   * snapshot. Every plan-changing success — checkout success, plan change,
   * cancel/resume, login (password or MFA) — ends here.
   */
  async fetchStatus(): Promise<{ success: boolean; data?: unknown; error?: string }> {
    this.loading.subscription = true;
    this.errors.subscription = null;
    // The answer is applied to the user who asked; a logout or account switch
    // while the request is in flight must not write one user's plan onto another.
    const requestedFor = authStore.user?.id ?? null;

    try {
      // W13-2: backend UserSubscriptionDto now carries the real persisted
      // subscription fields (id, period dates, amount, trial dates,
      // cancelAtPeriodEnd, isActive). We copy them straight through —
      // no more synthesised id: '' / amount: 0 placeholders.
      type StatusResponse = {
        plan: string;
        status: string;
        renewsOn?: string;
        features: string[];
        id?: string | null;
        currentPeriodStart?: string | null;
        currentPeriodEnd?: string | null;
        amount?: number | null;
        currency?: string | null;
        isActive?: boolean;
        cancelAtPeriodEnd?: boolean;
        trialStart?: string | null;
        trialEnd?: string | null;
        pastDue?: boolean;
        pastDueStatus?: string | null;
        pastDuePlan?: string | null;
        graceEndsAt?: string | null;
        pendingPlan?: string | null;
        pendingInterval?: string | null;
        pendingChangeAt?: string | null;
        complimentary?: boolean;
      };
      const response = await apiService.get<StatusResponse>('/api/subscription/status');

      if (response.success && response.data) {
        const statusData = response.data;

        if (statusData.plan.toLowerCase() !== 'free') {
          this.currentSubscription = {
            id: statusData.id ?? '',
            planId: statusData.plan,
            status: statusData.status,
            currentPeriodStart: statusData.currentPeriodStart ?? '',
            currentPeriodEnd: statusData.currentPeriodEnd ?? statusData.renewsOn ?? '',
            amount: statusData.amount ?? 0,
            currency: statusData.currency ?? 'USD',
            isActive: statusData.isActive ?? statusData.status === 'active',
            cancelAtPeriodEnd: statusData.cancelAtPeriodEnd ?? false,
            trialStart: statusData.trialStart ?? undefined,
            trialEnd: statusData.trialEnd ?? undefined,
            // S10 (FIND-103): a downgrade waits for the period end; the card names the date.
            pendingPlanId: statusData.pendingPlan ?? null,
            pendingInterval: statusData.pendingInterval
              ? (statusData.pendingInterval === 'year' ? 'year' : 'month')
              : null,
            pendingChangeAt: statusData.pendingChangeAt ?? null,
            // S12 (FIND-105): an admin grant — no Stripe actions apply.
            complimentary: statusData.complimentary === true,
          };
        } else {
          this.currentSubscription = null;
        }
        this.pastDue = toPastDueNotice(statusData);
        this.applyToAuthUser(requestedFor, statusData);
        return { success: true, data: statusData };
      }
      this.errors.subscription = response.error || 'Failed to load subscription status';
      return { success: false, error: this.errors.subscription };
    } catch (error) {
      this.errors.subscription = error instanceof Error ? error.message : 'Unknown error';
      return { success: false, error: this.errors.subscription };
    } finally {
      this.loading.subscription = false;
    }
  }

  /**
   * Write a /api/subscription/status answer onto `authStore.user.subscription`
   * and the persisted user, when the signed-in user is still the one it was
   * fetched for.
   */
  private applyToAuthUser(
    requestedFor: string | null,
    statusData: Parameters<typeof normalizeSubscriptionStatus>[0]
  ): void {
    const user = authStore.user;
    if (!user || requestedFor === null || user.id !== requestedFor) return;

    const updated = { ...user, subscription: normalizeSubscriptionStatus(statusData) };
    authStore.setUser(updated);
    if (typeof window !== 'undefined') {
      try {
        localStorage.setItem(LocalStorageKeys.UserData, JSON.stringify(updated));
      } catch {
        // Storage full or blocked: the in-memory user is still current.
      }
    }
  }

  /**
   * Fetch usage statistics for the current subscription.
   */
  async fetchUsage(): Promise<void> {
    this.loading.usage = true;
    this.errors.usage = null;

    try {
      const response = await apiService.get<UsageStatistics>('/api/subscription/usage');
      if (response.success && response.data) {
        this.usage = response.data;
      } else {
        this.errors.usage = response.error || 'Failed to load usage statistics';
      }
    } catch (error) {
      this.errors.usage = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.usage = false;
    }
  }

  /**
   * Fetch billing history.
   */
  async fetchBillingHistory(page: number = 1, pageSize: number = 20): Promise<void> {
    this.loading.billingHistory = true;
    this.errors.billingHistory = null;

    try {
      const response = await apiService.get<BillingHistoryItem[]>(
        `/api/subscription/billing-history?page=${page}&pageSize=${pageSize}`
      );
      if (response.success && response.data) {
        this.billingHistory = response.data;
      } else {
        this.errors.billingHistory = response.error || 'Failed to load billing history';
      }
    } catch (error) {
      this.errors.billingHistory = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.billingHistory = false;
    }
  }

  /**
   * Fetch upcoming billing information.
   */
  async fetchUpcomingBilling(): Promise<void> {
    this.loading.upcomingBilling = true;
    this.errors.upcomingBilling = null;

    try {
      const response = await apiService.get<UpcomingBilling>('/api/subscription/upcoming-billing');
      if (response.success && response.data) {
        this.upcomingBilling = response.data;
      } else {
        this.errors.upcomingBilling = response.error || 'Failed to load upcoming billing';
      }
    } catch (error) {
      this.errors.upcomingBilling = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.upcomingBilling = false;
    }
  }

  /**
   * Cross-route dedupe wrappers. These are the methods page-level callers
   * (layout initialize, route onMount, etc.) should use; they short-circuit
   * if the cached value is younger than its TTL and coalesce concurrent
   * callers onto a single in-flight promise.
   */
  async ensureFreshPlans(force = false): Promise<void> {
    const fresh = !force && Date.now() - this.lastFetched.plans < TTL_PLANS_MS && this.plans.length > 0;
    if (fresh) return;
    if (this.inFlight.plans) return this.inFlight.plans;
    const promise = this.fetchPlans()
      .then(() => {
        this.lastFetched.plans = Date.now();
      })
      .finally(() => {
        this.inFlight.plans = null;
      });
    this.inFlight.plans = promise;
    return promise;
  }

  async ensureFreshStatus(force = false): Promise<void> {
    const fresh = !force && Date.now() - this.lastFetched.status < TTL_STATUS_MS && this.lastFetched.status > 0;
    if (fresh) return;
    if (this.inFlight.status) return this.inFlight.status;
    const promise = this.fetchStatus()
      .then(() => {
        this.lastFetched.status = Date.now();
      })
      .finally(() => {
        this.inFlight.status = null;
      });
    this.inFlight.status = promise;
    return promise;
  }

  async ensureFreshUsage(force = false): Promise<void> {
    const fresh = !force && Date.now() - this.lastFetched.usage < TTL_USAGE_MS && this.usage !== null;
    if (fresh) return;
    if (this.inFlight.usage) return this.inFlight.usage;
    const promise = this.fetchUsage()
      .then(() => {
        this.lastFetched.usage = Date.now();
      })
      .finally(() => {
        this.inFlight.usage = null;
      });
    this.inFlight.usage = promise;
    return promise;
  }

  /**
   * Invalidate cached subscription slices so the next ensureFresh* call
   * re-hits the network. Use after any client-driven mutation (subscribe,
   * cancel, update, plan change) or on receipt of a server push that
   * indicates subscription state changed.
   */
  invalidate(slice?: 'plans' | 'status' | 'usage'): void {
    if (!slice || slice === 'plans') this.lastFetched.plans = 0;
    if (!slice || slice === 'status') this.lastFetched.status = 0;
    if (!slice || slice === 'usage') this.lastFetched.usage = 0;
  }

  /**
   * S09 (FIND-102, FIND-022): open the Stripe-hosted Customer Portal, where the user adds,
   * replaces and removes cards and sees invoices. The SPA never renders card inputs — card
   * data only ever goes to Stripe's own page. On success the browser leaves for Stripe (and
   * Stripe sends it back to /app/billing); on failure the answer's code says why:
   * BILLING_UNAVAILABLE (no Stripe on this server), NO_BILLING_ACCOUNT (never subscribed),
   * BILLING_PORTAL_FAILED (Stripe refused). The caller renders the message; no toast here.
   */
  async openBillingPortal(
    navigate: (url: string) => void = (url) => window.location.assign(url)
  ): Promise<{ success: boolean; error?: string; code?: string }> {
    this.loading.portal = true;
    this.errors.portal = null;

    try {
      const returnUrl = `${window.location.origin}/app/billing`;
      const response = await apiService.post<BillingPortalSession>(
        '/api/billing/portal-session',
        { returnUrl },
        { silent: true }
      );
      if (response.success && response.data?.url) {
        navigate(response.data.url);
        return { success: true };
      }
      const errorMsg = response.error || 'Could not open the billing portal';
      this.errors.portal = errorMsg;
      return { success: false, error: errorMsg, code: response.errorDetails?.code };
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.portal = errorMsg;
      return { success: false, error: errorMsg };
    } finally {
      this.loading.portal = false;
    }
  }

  /**
   * Create a Stripe Checkout Session and return the URL to redirect to.
   * This is the preferred method for new subscriptions as it uses Stripe's
   * hosted checkout page which handles all payment collection and 3D Secure.
   */
  async createCheckoutSession(planId: string, interval: BillingInterval = 'month'): Promise<CheckoutSessionAttempt> {
    this.loading.checkout = true;
    this.errors.checkout = null;

    try {
      const successUrl = `${window.location.origin}/checkout/success`;
      const cancelUrl = `${window.location.origin}/pricing`;

      // silent: this method owns the user-facing message (and the SUBSCRIPTION_EXISTS
      // path shows none), so apiService's generic "API Error" toast is suppressed.
      // S05 (FIND-082): the interval is sent, so an annual choice is billed annually.
      const response = await apiService.post<CheckoutSessionResult>('/api/subscription/create-checkout-session', {
        planId,
        interval,
        successUrl,
        cancelUrl
      }, { silent: true });

      if (response.success && response.data?.url) {
        return { success: true, url: response.data.url };
      } else {
        const errorMsg = response.error || 'Failed to create checkout session';

        // S03 (FIND-083): the user already pays for a live subscription. Not an error —
        // the caller routes to plan change. The status refresh lets that page render the
        // subscription the server just told us about.
        if (response.errorDetails?.code === SUBSCRIPTION_EXISTS) {
          const details = (response.errorDetails.details ?? {}) as Partial<SubscriptionExistsDetails>;
          await this.fetchStatus();
          return {
            success: false,
            error: errorMsg,
            code: SUBSCRIPTION_EXISTS,
            existing: {
              currentPlanId: details.currentPlanId ?? this.currentSubscription?.planId ?? '',
              currentStatus: details.currentStatus ?? this.currentSubscription?.status ?? '',
              requestedPlanId: details.requestedPlanId ?? planId
            }
          };
        }

        this.errors.checkout = errorMsg;

        // S06 (FIND-107): 503 BILLING_UNAVAILABLE means the server has no Stripe. Not an
        // error in the user's request — the caller renders the billing-unavailable state
        // (pricing routes to /checkout, which shows the order summary and says so), so no
        // toast. Matched on the envelope's code, never on message text.
        if (response.errorDetails?.code !== BILLING_UNAVAILABLE) {
          notifications.add({
            type: 'error',
            title: 'Checkout Error',
            message: errorMsg,
            duration: 5000
          });
        }

        return { success: false, error: errorMsg, code: response.errorDetails?.code };
      }
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.checkout = errorMsg;

      notifications.add({
        type: 'error',
        title: 'Checkout Error',
        message: errorMsg,
        duration: 5000
      });

      return { success: false, error: errorMsg };
    } finally {
      this.loading.checkout = false;
    }
  }

  /**
   * Subscribe to a plan with the given payment method.
   */
  async subscribe(request: SubscribeRequest): Promise<{ success: boolean; result?: SubscriptionResult; error?: string }> {
    this.loading.subscribe = true;
    this.errors.subscribe = null;

    try {
      const response = await apiService.post<SubscriptionResult>('/api/subscription/subscribe', request);
      if (response.success && response.data?.success) {
        // Mutating action — bust cached slices so subscribers see fresh data.
        this.invalidate('status');
        this.invalidate('usage');
        await this.fetchStatus();
        await this.fetchUsage();
        this.lastFetched.status = Date.now();
        this.lastFetched.usage = Date.now();

        notifications.add({
          type: 'success',
          title: 'Subscription Active!',
          message: `You're now subscribed to the ${this.currentPlan?.name || request.planId} plan.`,
          duration: 5000
        });

        return { success: true, result: response.data };
      } else {
        const errorMsg = response.data?.errorMessage || response.error || 'Subscription failed';
        this.errors.subscribe = errorMsg;

        notifications.add({
          type: 'error',
          title: 'Subscription Failed',
          message: errorMsg,
          duration: 5000
        });

        return { success: false, error: errorMsg };
      }
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.subscribe = errorMsg;

      notifications.add({
        type: 'error',
        title: 'Subscription Error',
        message: errorMsg,
        duration: 5000
      });

      return { success: false, error: errorMsg };
    } finally {
      this.loading.subscribe = false;
    }
  }

  /**
   * Cancel the current subscription.
   */
  async cancel(request: CancelSubscriptionRequest = {}): Promise<{ success: boolean; result?: CancellationResult; error?: string }> {
    this.loading.cancel = true;
    this.errors.cancel = null;

    try {
      const response = await apiService.post<CancellationResult>('/api/subscription/cancel', request);
      if (response.success && response.data?.success) {
        this.invalidate('status');
        await this.fetchStatus();
        this.lastFetched.status = Date.now();

        // S11 (FIND-100): the server confirmed an end-of-period cancel. If the status
        // re-read lags (or failed), still reflect that confirmed fact on the plan card
        // rather than showing a subscription that renews.
        if (!request.cancelImmediately && this.currentSubscription && !this.currentSubscription.cancelAtPeriodEnd) {
          this.currentSubscription = { ...this.currentSubscription, cancelAtPeriodEnd: true };
        }

        const message = request.cancelImmediately
          ? 'Your subscription has been canceled.'
          : `Your subscription will end on ${response.data.serviceEndDate ? new Date(response.data.serviceEndDate).toLocaleDateString() : 'the end of your billing period'}.`;

        notifications.add({
          type: 'info',
          title: 'Subscription Canceled',
          message,
          duration: 5000
        });

        return { success: true, result: response.data };
      } else {
        const errorMsg = response.data?.errorMessage || response.error || 'Cancellation failed';
        this.errors.cancel = errorMsg;

        notifications.add({
          type: 'error',
          title: 'Cancellation Failed',
          message: errorMsg,
          duration: 5000
        });

        return { success: false, error: errorMsg };
      }
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.cancel = errorMsg;

      notifications.add({
        type: 'error',
        title: 'Cancellation Error',
        message: errorMsg,
        duration: 5000
      });

      return { success: false, error: errorMsg };
    } finally {
      this.loading.cancel = false;
    }
  }

  /**
   * Update subscription (change plan, payment method, etc.).
   */
  async update(request: UpdateSubscriptionRequest): Promise<{ success: boolean; result?: SubscriptionResult; error?: string }> {
    this.loading.update = true;
    this.errors.update = null;

    try {
      const response = await apiService.put<SubscriptionResult>('/api/subscription/update', request);
      if (response.success && response.data?.success) {
        // Mutating action — bust cached slices so subscribers see fresh data.
        this.invalidate('status');
        this.invalidate('usage');
        await this.fetchStatus();
        await this.fetchUsage();
        this.lastFetched.status = Date.now();
        this.lastFetched.usage = Date.now();

        notifications.add({
          type: 'success',
          title: 'Subscription Updated',
          message: 'Your subscription has been updated successfully.',
          duration: 5000
        });

        return { success: true, result: response.data };
      } else {
        const errorMsg = response.data?.errorMessage || response.error || 'Update failed';
        this.errors.update = errorMsg;

        notifications.add({
          type: 'error',
          title: 'Update Failed',
          message: errorMsg,
          duration: 5000
        });

        return { success: false, error: errorMsg };
      }
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.update = errorMsg;

      notifications.add({
        type: 'error',
        title: 'Update Error',
        message: errorMsg,
        duration: 5000
      });

      return { success: false, error: errorMsg };
    } finally {
      this.loading.update = false;
    }
  }

  /**
   * Initialize the store by fetching all necessary data.
   * Skips fetches for data that is already populated (e.g., hydrated from
   * localStorage by the billing page) to avoid overriding locally-set state
   * with stale server-side data. Use refresh() to force a full re-fetch.
   */
  async initialize(): Promise<void> {
    // TTL-gated; safe to call from every authenticated route's onMount
    // without re-firing the three subscription endpoints on every nav.
    await Promise.all([
      this.ensureFreshPlans(),
      this.ensureFreshStatus(),
      this.ensureFreshUsage(),
    ]);
  }

  /**
   * Refresh the user's plan on authStore.user (and this store) from
   * /api/subscription/status, bypassing the status TTL. A thin, forcing
   * wrapper over {@link fetchStatus} — the one refresh path (S07, FIND-108).
   */
  async refreshSubscription(): Promise<{ success: boolean; data?: unknown; error?: string }> {
    if (!authStore.user || !authStore.token) {
      return { success: false, error: 'Not authenticated' };
    }

    this.invalidate('status');
    const result = await this.fetchStatus();
    if (result.success) {
      this.lastFetched.status = Date.now();
    }
    return result;
  }

  /**
   * Refresh all subscription data (always fetches from API).
   */
  async refresh(): Promise<void> {
    this.invalidate();
    await Promise.all([
      this.ensureFreshPlans(true),
      this.ensureFreshStatus(true),
      this.ensureFreshUsage(true),
    ]);
  }


  /**
   * Handle a subscription limit error from an API response.
   * Shows the upgrade prompt modal.
   */
  handleLimitError(error: SubscriptionLimitError): void {
    this.limitError = {
      visible: true,
      feature: error.data.feature,
      currentUsage: error.data.currentUsage,
      limit: error.data.limit,
      suggestedPlan: error.data.suggestedPlan,
      suggestedPlanName: error.data.suggestedPlanName || PLAN_DISPLAY_NAMES[error.data.suggestedPlan] || error.data.suggestedPlan
    };
  }

  /**
   * Dismiss the limit error / upgrade prompt.
   */
  dismissLimitError(): void {
    this.limitError.visible = false;
  }

  /**
   * Check if an API response is a subscription limit error and handle it.
   * Returns true if it was a limit error.
   */
  checkAndHandleLimitError(response: unknown): boolean {
    if (isSubscriptionLimitError(response)) {
      this.handleLimitError(response);
      return true;
    }
    return false;
  }


  /**
   * Get a plan by ID.
   */
  getPlanById(planId: string): SubscriptionPlan | undefined {
    return this.plans.find(p => p.id === planId);
  }

  /**
   * Check if user can use a specific feature based on their plan.
   * Admins and SuperAdmins have access to all features.
   */
  canUseFeature(feature: string): boolean {
    // Admins have access to all features
    if (authStore.isAdmin()) return true;

    const plan = this.currentPlan;
    if (!plan) return false;

    // Check if the feature is in the plan's feature list
    const featureLower = feature.toLowerCase();
    return plan.features.some(f => f.toLowerCase().includes(featureLower));
  }

  /**
   * Check if user has reached a limit.
   * Admins and SuperAdmins have unlimited access to all features.
   */
  hasReachedLimit(limitType: LimitType): boolean {
    // Admins have unlimited access; everything else delegates to the
    // pure helper so the math is testable in isolation.
    if (authStore.isAdmin()) return false;
    return svcHasReachedLimit(this.usage, limitType);
  }

  /**
   * Get usage percentage for a limit type.
   */
  getUsagePercentage(limitType: LimitType): number {
    return svcGetUsagePercentage(this.usage, limitType);
  }

  /**
   * Clear all errors.
   */
  clearErrors(): void {
    this.errors = {
      plans: null,
      subscription: null,
      usage: null,
      billingHistory: null,
      upcomingBilling: null,
      subscribe: null,
      cancel: null,
      update: null,
      portal: null,
      checkout: null
    };
  }

  /**
   * Reset store to initial state.
   */
  reset(): void {
    this.plans = [];
    this.currentSubscription = null;
    this.usage = null;
    this.billingHistory = [];
    this.upcomingBilling = null;
    this.pastDue = null;
    this.invalidate();
    this.limitError = {
      visible: false,
      feature: '',
      currentUsage: 0,
      limit: 0,
      suggestedPlan: '',
      suggestedPlanName: ''
    };
    this.clearErrors();
  }
}

// Export singleton instance
export const subscriptionStore = new SubscriptionStore();
