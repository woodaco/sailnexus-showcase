/**
 * S06 (FIND-104, FIND-107) — error codes the billing API answers with.
 *
 * Kept out of `$lib/types/subscription` on purpose (like `planChange.ts`): page tests
 * mock that module wholesale, and these values are behaviour, not types.
 */

/**
 * 503 from any billing action (checkout, subscribe, plan change, cancel, card update)
 * when the server has no Stripe credentials. Not a failure of the user's request: the
 * UI says billing is unavailable and that nothing was charged, without an error toast.
 */
export const BILLING_UNAVAILABLE = 'BILLING_UNAVAILABLE';

/** 400 from checkout/subscribe for a plan that is not sold (unknown, Free or internal). */
export const PLAN_NOT_PURCHASABLE = 'PLAN_NOT_PURCHASABLE';

/** S09: 409 from POST /api/billing/portal-session — the user has never had a Stripe customer. */
export const NO_BILLING_ACCOUNT = 'NO_BILLING_ACCOUNT';

/** S09: 502 from POST /api/billing/portal-session — Stripe refused to open the portal. */
export const BILLING_PORTAL_FAILED = 'BILLING_PORTAL_FAILED';
