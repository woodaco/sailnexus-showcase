/**
 * S05 (FIND-082): billing-interval helpers shared by pricing, checkout and billing.
 * Prices are always the catalog's (`/api/subscription/plans`), never derived client-side.
 */
import type { BillingInterval, SubscriptionPlan } from '$lib/types/subscription';

/**
 * S05 (FIND-082): the `?billing=` URL value (pricing → register → login → checkout)
 * as the interval checkout is created on. Anything but an annual spelling is monthly.
 */
export function billingParamToInterval(billing: string | null | undefined): BillingInterval {
  const value = (billing ?? '').trim().toLowerCase();
  return value === 'annual' || value === 'year' || value === 'yearly' ? 'year' : 'month';
}

/**
 * S05 (FIND-082): the catalog price of `plan` per `interval`, or null when the plan is
 * not sold on that interval. Never derived client-side (no "monthly × 10"): the amount
 * shown is the amount the backend charges.
 */
export function planPriceFor(
  plan: Pick<SubscriptionPlan, 'price' | 'annualPrice'>,
  interval: BillingInterval
): number | null {
  if (interval === 'year') {
    return typeof plan.annualPrice === 'number' ? plan.annualPrice : null;
  }
  return plan.price;
}

/**
 * S05 (FIND-082): whole-percent saving of paying yearly instead of twelve monthly
 * payments, or null when the plan has no annual price (or no saving).
 */
export function annualSavingsPercent(plan: Pick<SubscriptionPlan, 'price' | 'annualPrice'>): number | null {
  const annual = planPriceFor(plan, 'year');
  if (annual === null || plan.price <= 0) return null;
  const percent = Math.round((1 - annual / (plan.price * 12)) * 100);
  return percent > 0 ? percent : null;
}

/** Short per-interval suffix for a price ("mo" / "yr"). */
export function intervalShort(interval: string | null | undefined): 'mo' | 'yr' {
  return interval === 'year' ? 'yr' : 'mo';
}
