/**
 * S03 (FIND-083) — one live subscription per user.
 *
 * create-checkout-session answers 409 SUBSCRIPTION_EXISTS when the user already
 * pays for a live Stripe subscription; a second Checkout would start a second
 * subscription billing beside the first. Every caller (pricing, checkout, billing)
 * routes that answer to plan change on the existing subscription instead.
 *
 * Kept out of `$lib/types/subscription` on purpose: page tests mock that module
 * wholesale, and these values are behaviour, not types.
 */

/** Error code of the 409 create-checkout-session answer for an existing subscriber. */
export const SUBSCRIPTION_EXISTS = 'SUBSCRIPTION_EXISTS';

/** `error.details` of a SUBSCRIPTION_EXISTS answer (CheckoutSubscriptionExistsDetails). */
export interface SubscriptionExistsDetails {
  currentPlanId: string;
  currentStatus: string;
  requestedPlanId: string;
}

/** Result of `subscriptionStore.createCheckoutSession`. */
export interface CheckoutSessionAttempt {
  success: boolean;
  url?: string;
  error?: string;
  /** Machine-readable error code, e.g. {@link SUBSCRIPTION_EXISTS}. */
  code?: string;
  /** Present when `code === SUBSCRIPTION_EXISTS`. */
  existing?: SubscriptionExistsDetails;
}

/**
 * Billing-page URL that opens plan change for `planId` (the SUBSCRIPTION_EXISTS route).
 * S05 review: `interval` is the billing interval the visitor chose on pricing/checkout;
 * it travels as `&billing=annual|monthly` so the plan change bills on it instead of
 * silently keeping the subscription's current interval.
 */
export function planChangeUrl(planId: string, interval?: 'month' | 'year'): string {
  const base = `/app/billing?change_plan=${encodeURIComponent(planId)}`;
  if (!interval) return base;
  return `${base}&billing=${interval === 'year' ? 'annual' : 'monthly'}`;
}
