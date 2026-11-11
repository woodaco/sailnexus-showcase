/**
 * Subscription-related TypeScript interfaces matching backend DTOs.
 * These types are used throughout the subscription, billing, and pricing features.
 */

/**
 * S05 (FIND-082): a recurring billing interval, spelled as the API and Stripe spell it.
 */
export type BillingInterval = 'month' | 'year';

/**
 * Represents a subscription plan available for purchase.
 * Matches SubscriptionPlanDto from the backend.
 */
export interface SubscriptionPlan {
  /** Unique identifier for the plan (e.g., "free", "basic", "pro", "enterprise") */
  id: string;
  /** Display name of the plan */
  name: string;
  /** Description of the plan benefits */
  description: string;
  /** Monthly price */
  price: number;
  /** Currency code (e.g., "USD") */
  currency: string;
  /** Interval of `price` (always "month") */
  interval: string;
  /** S05 (FIND-082): price per year, or null when the plan is not sold annually */
  annualPrice?: number | null;
  /** S05 (FIND-082): the intervals checkout accepts for this plan */
  intervals?: BillingInterval[];
  /** S06 (FIND-104): true when checkout sells this plan (public paid plans; Free is false) */
  purchasable?: boolean;
  /** List of features included in the plan */
  features: string[];

  // Numeric limits
  /** Maximum number of favorites allowed (-1 for unlimited) */
  maxFavorites: number;
  /** Maximum number of alerts allowed (-1 for unlimited) */
  maxAlerts: number;
  /** Maximum number of saved searches allowed (-1 for unlimited, 0 for none) */
  maxSavedSearches: number;

  // Feature flags
  /** Whether AI features are available (recommendations, market intelligence) */
  canUseAI: boolean;
  /** Whether SMS notifications are available */
  canUseSMS: boolean;
  /** Whether CSV export is available */
  canExportCSV: boolean;
  /** Whether Excel/PDF export is available */
  canExportExcelPdf: boolean;
  /** Whether custom scrapers can be created (Enterprise only) */
  canCreateScrapers: boolean;
  /** Whether API access is available (Enterprise only) */
  canAccessAPI: boolean;

  /** Whether this plan is marked as popular/recommended */
  isPopular: boolean;
  /** Stripe product ID for this plan */
  stripeProductId?: string;
  /** Stripe price ID for this plan */
  stripePriceId?: string;
  /** Number of trial days (0 for no trial) */
  trialPeriodDays: number;
  /** One-time setup fee */
  setupFee: number;
}

/**
 * Represents a user's active subscription.
 * Matches SubscriptionDto from the backend.
 */
export interface Subscription {
  /** Unique identifier for the subscription */
  id: string;
  /** ID of the subscription plan */
  planId: string;
  /** Current status (e.g., "active", "canceled", "past_due", "trialing") */
  status: string;
  /** Start date of the current billing period */
  currentPeriodStart: string;
  /** End date of the current billing period */
  currentPeriodEnd: string;
  /** Amount charged per billing cycle */
  amount: number;
  /** S05 (FIND-082): the billing cycle `amount` is charged on */
  interval?: BillingInterval;
  /** Currency code */
  currency: string;
  /** Whether the subscription is currently active */
  isActive: boolean;
  /** Whether the subscription will be canceled at the end of the current period */
  cancelAtPeriodEnd: boolean;
  /** Start date of the trial period, if applicable */
  trialStart?: string;
  /** End date of the trial period, if applicable */
  trialEnd?: string;
  /**
   * S10 (FIND-103): a downgrade waiting for the end of the paid period — the plan it
   * moves to. `planId` is kept (with its features) until `pendingChangeAt`.
   */
  pendingPlanId?: string | null;
  /** S10: the interval the pending plan is billed on. */
  pendingInterval?: BillingInterval | null;
  /** S10: ISO-8601 UTC instant the pending change takes effect (the period end). */
  pendingChangeAt?: string | null;
  /**
   * S12 (FIND-105): the plan was granted by an admin — complimentary, with no Stripe
   * subscription behind it. Stripe actions (change plan, cancel, payment methods) do not
   * apply; the server refuses them with 409 COMPLIMENTARY_PLAN.
   */
  complimentary?: boolean;
  /** Additional metadata associated with the subscription */
  metadata?: Record<string, string>;
  /** Client secret for payment confirmation (Stripe) */
  clientSecret?: string;
}

/**
 * Current usage statistics for a subscription.
 * Matches UsageStatisticsDto from the backend.
 */
export interface UsageStatistics {
  /** Name of the current subscription plan */
  planName: string;

  // Numeric usage
  /** Number of favorites currently in use */
  favoritesUsed: number;
  /** Maximum favorites allowed by the plan (-1 for unlimited) */
  maxFavorites: number;
  /** Number of alerts currently in use */
  alertsUsed: number;
  /** Maximum alerts allowed by the plan (-1 for unlimited) */
  maxAlerts: number;
  /** Number of saved searches currently in use */
  savedSearchesUsed: number;
  /** Maximum saved searches allowed by the plan (-1 for unlimited, 0 for none) */
  maxSavedSearches: number;

  // Feature flags (what the user can access)
  /** Whether AI features are available */
  canUseAI: boolean;
  /** Whether SMS notifications are available */
  canUseSMS: boolean;
  /** Whether CSV export is available */
  canExportCSV: boolean;
  /** Whether Excel/PDF export is available */
  canExportExcelPdf: boolean;
  /** Whether custom scrapers can be created */
  canCreateScrapers: boolean;
  /** Whether API access is available */
  canAccessAPI: boolean;

  /** Start of the current usage period */
  periodStart: string;
  /** End of the current usage period */
  periodEnd: string;
  /** Overall usage percentage (0-100) */
  usagePercentage: number;

  // NOTE: scrapers and API access are binary plan capabilities
  // (canCreateScrapers / canAccessAPI), not per-user consumable quotas —
  // there is no per-user scraper count and no API-call tracking — so they
  // are surfaced as plan features (PricingCard / FeatureGate), never as
  // usage bars. Do not add scrapersUsed/maxApiCalls-style fields back here.
}

/**
 * Represents a billing history entry/invoice.
 * Matches BillingHistoryDto from the backend.
 */
export interface BillingHistoryItem {
  /** Unique identifier for the invoice */
  id: string;
  /** Date of the invoice */
  date: string;
  /** Total amount charged */
  amount: number;
  /** Currency code */
  currency: string;
  /** Payment status (e.g., "paid", "pending", "failed") */
  status: string;
  /** Description of the charge */
  description: string;
  /** URL to view the invoice online */
  invoiceUrl: string;
  /** URL to download the invoice PDF */
  downloadUrl: string;
  /** Invoice number for reference */
  invoiceNumber: string;
  /** Start of the billing period */
  periodStart: string;
  /** End of the billing period */
  periodEnd: string;
  /** Subtotal before tax */
  subtotal: number;
  /** Tax amount */
  tax: number;
  /** Total amount including tax */
  total: number;
}

/**
 * Represents a saved payment method.
 * Matches PaymentMethodDto from the backend.
 */
export interface PaymentMethod {
  /** Unique identifier for the payment method */
  id: string;
  /** Type of payment method (e.g., "card") */
  type: string;
  /** Last 4 digits of the card number */
  last4?: string;
  /** Card brand (e.g., "visa", "mastercard") */
  brand?: string;
  /** Card expiration month (1-12) */
  expiryMonth: number;
  /** Card expiration year (4 digits) */
  expiryYear: number;
  /** Whether this is the default payment method */
  isDefault: boolean;
}

/**
 * Result of a subscription operation.
 * Matches SubscriptionResultDto from the backend.
 */
export interface SubscriptionResult {
  /** Whether the operation was successful */
  success: boolean;
  /** ID of the created/updated subscription */
  subscriptionId?: string;
  /** Error message if the operation failed */
  errorMessage?: string;
  /** Error code for programmatic handling */
  errorCode?: string;
  /** The subscription details */
  subscription?: Subscription;
  /** The payment method used */
  paymentMethod?: PaymentMethod;
  /** Proration amount for plan changes */
  prorationAmount?: number;
  /** Date of the next billing cycle */
  nextBillingDate?: string;
  /** Client secret for payment confirmation (Stripe) */
  clientSecret?: string;
}

/**
 * Result of a cancellation request.
 * Matches CancellationResultDto from the backend.
 */
export interface CancellationResult {
  /** Whether the cancellation was successful */
  success: boolean;
  /** Error message if the cancellation failed */
  errorMessage?: string;
  /** Error code for programmatic handling */
  errorCode?: string;
  /** Date when the cancellation was processed */
  cancellationDate?: string;
  /** Date when service will end */
  serviceEndDate?: string;
  /** Refund amount, if applicable */
  refundAmount?: number;
  /** Whether a refund was issued */
  hasRefund: boolean;
  /** The recorded cancellation reason */
  cancellationReason: string;
  /** Whether access continues until the end of the period */
  accessUntilPeriodEnd: boolean;
}

/**
 * Upcoming billing information.
 * Matches UpcomingBillingDto from the backend.
 */
export interface UpcomingBilling {
  /** Date of the next billing cycle */
  nextBillingDate: string;
  /** Amount to be charged */
  amount: number;
  /** Currency code */
  currency: string;
  /** Description of the charge */
  description: string;
  /** Name of the subscription plan */
  planName: string;
  /** Billing interval description */
  billingInterval: string;
  /** Payment method that will be charged */
  paymentMethod?: PaymentMethod;
  /** Subtotal before tax and discounts */
  subtotalAmount: number;
  /** Tax amount */
  taxAmount: number;
  /** Whether auto-renewal is enabled */
  autoRenewal: boolean;
  /** Number of days until the next billing */
  daysUntilDue: number;
  /** Proration amount for plan changes */
  prorationAmount?: number;
}

/**
 * Request to subscribe to a plan.
 * Matches SubscribeRequestDto from the backend.
 */
export interface SubscribeRequest {
  /** ID of the plan to subscribe to */
  planId: string;
  /** ID of the payment method to use (from Stripe) */
  paymentMethodId: string;
  /** Additional metadata for the subscription */
  metadata?: Record<string, string>;
  /** Whether to use annual billing (vs monthly) */
  annualBilling?: boolean;
  /** Coupon code to apply, if any */
  couponCode?: string;
}

/**
 * Request to cancel a subscription.
 * Matches CancelSubscriptionRequestDto from the backend.
 */
export interface CancelSubscriptionRequest {
  /** Reason for cancellation */
  reason?: string;
  /** Whether to cancel immediately (vs end of period) */
  cancelImmediately?: boolean;
  /** Additional feedback about the cancellation */
  feedback?: string;
}

/**
 * Request to update a subscription.
 * Matches UpdateSubscriptionRequestDto from the backend.
 */
export interface UpdateSubscriptionRequest {
  /** New plan ID to switch to */
  newPlanId?: string;
  /** Whether to cancel at period end */
  cancelAtPeriodEnd?: boolean;
  /** New payment method ID */
  paymentMethodId?: string;
  /** Updated metadata */
  metadata?: Record<string, string>;
}

/**
 * S09: answer of POST /api/billing/portal-session — the Stripe-hosted Customer Portal URL
 * (single use, short-lived) the browser is sent to for card management.
 */
export interface BillingPortalSession {
  url: string;
}

/**
 * Request for creating a Stripe Checkout Session.
 */
export interface CreateCheckoutSessionRequest {
  /** ID of the plan to subscribe to */
  planId: string;
  /** URL to redirect to after successful checkout */
  successUrl: string;
  /** URL to redirect to if the user cancels checkout */
  cancelUrl: string;
}

/**
 * Response from creating a Stripe Checkout Session.
 */
export interface CheckoutSessionResult {
  /** The Stripe Checkout Session ID */
  sessionId: string;
  /** The URL to redirect the user to for checkout */
  url: string;
}

/**
 * Error response when a subscription limit is reached (403 status).
 * Used to show upgrade prompts to users.
 */
export interface SubscriptionLimitError {
  /** Whether the request was successful (always false for limit errors) */
  success: false;
  /** Error code identifying this as a subscription limit error */
  error: 'subscription_limit_reached';
  /** Detailed error data */
  data: {
    /** The feature that hit its limit (e.g., "alerts", "favorites", "api_calls") */
    feature: string;
    /** Current usage count */
    currentUsage: number;
    /** Maximum allowed by the plan */
    limit: number;
    /** Suggested plan to upgrade to */
    suggestedPlan: string;
    /** Display name of the suggested plan */
    suggestedPlanName?: string;
  };
}

/**
 * S08 (FIND-101): a renewal payment failed and is still owed. From
 * `/api/subscription/status` (`pastDue`, `pastDueStatus`, `pastDuePlan`, `graceEndsAt`).
 *
 * While `status` is `past_due` and `graceEndsAt` is in the future the user keeps
 * `planId`; after it (or once Stripe gives up and marks the subscription `unpaid`)
 * they read as Free until the card is fixed and Stripe collects the invoice.
 */
export interface PastDueNotice {
  /** The paid plan at stake (e.g. "pro"). */
  planId: string;
  /** Stripe status: `past_due` (retrying) or `unpaid` (retries exhausted). */
  status: 'past_due' | 'unpaid';
  /** ISO-8601 UTC instant the grace window ends (or ended); null if unknown. */
  graceEndsAt: string | null;
}

/**
 * True while a past-due subscriber still has their plan: status `past_due` and a
 * grace deadline in the future. Mirrors the backend's ActiveSubscriptions rule.
 */
export function isInPastDueGrace(notice: PastDueNotice | null | undefined, now: Date = new Date()): boolean {
  if (!notice || notice.status !== 'past_due' || !notice.graceEndsAt) return false;
  const end = new Date(notice.graceEndsAt).getTime();
  return Number.isFinite(end) && end > now.getTime();
}

/**
 * User's subscription status summary (simplified view).
 * Used in auth store and profile displays.
 */
export interface UserSubscriptionStatus {
  /** Current plan ID */
  plan: string;
  /** Subscription status */
  status: string;
  /** Renewal date (ISO string) */
  renewsOn?: string;
  /** List of enabled features */
  features: string[];
}

/**
 * Type guard to check if an API error is a subscription limit error.
 */
export function isSubscriptionLimitError(error: unknown): error is SubscriptionLimitError {
  if (typeof error !== 'object' || error === null) return false;
  const e = error as Record<string, unknown>;
  return (
    e.success === false &&
    e.error === 'subscription_limit_reached' &&
    typeof e.data === 'object' &&
    e.data !== null
  );
}

/**
 * Helper to format price for display.
 */
export function formatPrice(price: number, currency: string = 'USD'): string {
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: currency,
  }).format(price);
}

/**
 * Helper to check if a limit is unlimited (-1).
 */
export function isUnlimited(limit: number): boolean {
  return limit === -1;
}

/**
 * Helper to format a limit for display.
 */
export function formatLimit(limit: number): string {
  return isUnlimited(limit) ? 'Unlimited' : limit.toLocaleString();
}

/**
 * Helper to calculate usage percentage.
 */
export function calculateUsagePercentage(used: number, limit: number): number {
  if (isUnlimited(limit)) return 0;
  if (limit === 0) return 100;
  return Math.min(100, Math.round((used / limit) * 100));
}

/**
 * Subscription plan tiers in order.
 */
export const PLAN_TIERS = ['free', 'basic', 'pro', 'enterprise'] as const;
export type PlanTier = typeof PLAN_TIERS[number];

/**
 * Check if one plan is higher tier than another.
 */
export function isHigherTier(planA: string, planB: string): boolean {
  const tierA = PLAN_TIERS.indexOf(planA as PlanTier);
  const tierB = PLAN_TIERS.indexOf(planB as PlanTier);
  if (tierA === -1 || tierB === -1) return false;
  return tierA > tierB;
}

