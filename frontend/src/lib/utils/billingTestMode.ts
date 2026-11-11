/**
 * Test-mode (E2E) billing state utilities.
 *
 * The /app/billing page hydrates a synthetic billing snapshot from
 * localStorage when the `e2e_mode` flag is set, so Playwright suites
 * can drive the UI without a live backend. This module owns every
 * read/write of those localStorage keys behind a typed surface.
 *
 * Plain TypeScript — no Svelte runes — so it can be used from
 * components, tests, or vanilla helpers.
 */

import { LocalStorageKeys } from '$lib/constants/localStorage';
import type {
  SubscriptionPlan,
  Subscription,
  BillingHistoryItem
} from '$lib/types/subscription';

/** localStorage flag key indicating the app is running under E2E test mode. */
export const E2E_MODE_KEY = 'e2e_mode';

/** Static catalog of plans recognised by the billing page in test mode. */
export interface TestModePlanDescriptor {
  id: string;
  name: string;
  price: number;
  features: string[];
}

/**
 * Raw shape persisted under `LocalStorageKeys.UserData` by the E2E
 * harness. Only the fields the billing page consumes are typed here;
 * additional fields are tolerated and ignored.
 */
export interface TestModeBillingState {
  subscription?: {
    plan?: string;
    status?: string;
    nextBillingDate?: string;
    cancelAtPeriodEnd?: boolean;
  };
}

/** Hydrated billing snapshot derived from {@link TestModeBillingState}. */
export interface HydratedBillingSnapshot {
  subscription: Subscription;
  plans: SubscriptionPlan[];
  billingHistory: BillingHistoryItem[];
}

// Track whether we've already warned about a leaked `e2e_mode` flag so the
// console isn't spammed on every call.
let _prodLeakWarned = false;

/**
 * True when running in a browser with the `e2e_mode` flag set AND we are
 * actually in a dev/test build. Production builds explicitly refuse to
 * honor the flag — if it's present in prod, log a single console.warn so
 * a leaked flag is loud and obvious.
 */
export function isTestModeActive(): boolean {
  if (typeof window === 'undefined') return false;
  const flagPresent = window.localStorage.getItem(E2E_MODE_KEY) !== null;
  if (!flagPresent) return false;

  // import.meta.env is replaced at build time by Vite. DEV is true in the
  // dev server; MODE === 'test' covers vitest / Playwright runs that build
  // with `--mode test`. Anything else (production builds) ignores the flag.
  const env = import.meta.env;
  const isDevOrTest = !!(env && (env.DEV || env.MODE === 'test'));
  if (!isDevOrTest) {
    if (!_prodLeakWarned) {
      _prodLeakWarned = true;
      // eslint-disable-next-line no-console
      console.warn(
        '[billingTestMode] localStorage.e2e_mode is set in a production build. ' +
          'Ignoring test-mode hydration. Clear the flag to silence this warning.'
      );
    }
    return false;
  }
  return true;
}

/**
 * Read and JSON-parse the test-mode billing state. Returns `null`
 * when not in a browser, when no payload is stored, or when the
 * payload fails to parse.
 */
export function getTestModeBillingState(): TestModeBillingState | null {
  if (typeof window === 'undefined') return null;
  const raw = window.localStorage.getItem(LocalStorageKeys.UserData);
  if (!raw) return null;
  try {
    return JSON.parse(raw) as TestModeBillingState;
  } catch {
    return null;
  }
}

/** Persist the test-mode billing state. */
export function setTestModeBillingState(state: TestModeBillingState): void {
  if (typeof window === 'undefined') return;
  window.localStorage.setItem(
    LocalStorageKeys.UserData,
    JSON.stringify(state)
  );
}

/** Remove the test-mode billing state and the `e2e_mode` flag. */
export function clearTestModeBillingState(): void {
  if (typeof window === 'undefined') return;
  window.localStorage.removeItem(LocalStorageKeys.UserData);
  window.localStorage.removeItem(E2E_MODE_KEY);
}

/**
 * Build the list of plan rows the billing page exposes in test mode.
 *
 * IMPORTANT: Enterprise features are ordered so the first two entries
 * (used as preview text in plan-selection buttons) do NOT contain the
 * substring "Pro". Playwright selectors like `button:has-text('Pro')`
 * would otherwise match the Enterprise button when selecting Pro.
 */
export function buildKnownPlans(): TestModePlanDescriptor[] {
  return [
    { id: 'free', name: 'Free', price: 0, features: ['5 favorites', '3 alerts'] },
    {
      id: 'pro',
      name: 'Pro',
      price: 29,
      features: [
        'AI-powered recommendations',
        'Market intelligence',
        'Price predictions',
        'SMS notifications',
        'Unlimited alerts',
        'Unlimited saved searches',
        'Advanced filters'
      ]
    },
    {
      id: 'enterprise',
      name: 'Enterprise',
      price: 99,
      features: [
        'API access',
        'Custom scrapers',
        'Bulk export',
        'Priority support',
        'Custom integrations',
        'Dedicated account manager',
        'All premium features'
      ]
    }
  ];
}

function descriptorToPlan(p: TestModePlanDescriptor): SubscriptionPlan {
  return {
    id: p.id,
    name: p.name,
    price: p.price,
    currency: 'USD',
    interval: 'month',
    features: p.features,
    description: `${p.name} plan`,
    isPopular: p.id === 'pro',
    trialPeriodDays: 0,
    maxFavorites: p.id === 'free' ? 5 : -1,
    maxAlerts: p.id === 'free' ? 3 : -1,
    maxSavedSearches: p.id === 'free' ? 1 : -1,
    canUseAI: p.id !== 'free',
    canUseSMS: p.id !== 'free',
    canExportCSV: p.id !== 'free',
    canExportExcelPdf: p.id === 'enterprise',
    canCreateScrapers: p.id === 'enterprise',
    canAccessAPI: p.id === 'enterprise',
    setupFee: 0
  } as SubscriptionPlan;
}

/**
 * Compose the full hydrated billing snapshot from a parsed test-mode
 * state payload. Returns `null` when the payload contains no
 * subscription block (nothing meaningful to hydrate).
 */
export function buildHydratedSnapshot(
  state: TestModeBillingState
): HydratedBillingSnapshot | null {
  if (!state.subscription) return null;

  const knownPlans = buildKnownPlans();
  const planKey = state.subscription.plan?.toLowerCase() || 'free';
  const planPrice = knownPlans.find((p) => p.id === planKey)?.price ?? 0;
  const subStatus = state.subscription.status || 'active';

  const subscription: Subscription = {
    id: 'sub_test_' + planKey,
    planId: planKey,
    status: subStatus,
    currentPeriodEnd:
      state.subscription.nextBillingDate ||
      new Date(Date.now() + 30 * 24 * 60 * 60 * 1000).toISOString(),
    currentPeriodStart: new Date().toISOString(),
    amount: planPrice,
    currency: 'USD',
    cancelAtPeriodEnd:
      state.subscription.cancelAtPeriodEnd === true ||
      subStatus === 'cancelling' ||
      subStatus === 'canceled' ||
      subStatus === 'cancelled',
    isActive: subStatus === 'active' || subStatus === 'trialing'
  } as Subscription;

  const plans = knownPlans.map(descriptorToPlan);

  let billingHistory: BillingHistoryItem[] = [];
  if (state.subscription.plan && state.subscription.plan !== 'free') {
    const invoiceDate = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000);
    const invoiceAmount =
      knownPlans.find((p) => p.name === state.subscription?.plan)?.price ?? 29;
    billingHistory = [
      {
        id: 'inv_test_001',
        date: invoiceDate.toISOString(),
        description: `${state.subscription.plan} Plan - Monthly`,
        amount: invoiceAmount,
        currency: 'USD',
        status: 'paid',
        invoiceNumber: 'INV-2026-001',
        invoiceUrl: '#',
        downloadUrl: '#',
        periodStart: invoiceDate.toISOString(),
        periodEnd: new Date().toISOString(),
        subtotal: invoiceAmount,
        tax: 0,
        total: invoiceAmount
      } as BillingHistoryItem
    ];
  }

  return { subscription, plans, billingHistory };
}
