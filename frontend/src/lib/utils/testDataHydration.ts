/**
 * Test-mode hydration entry point for the /app/billing page.
 *
 * Encapsulates the localStorage-driven E2E hydration that previously lived
 * inline in `+page.svelte`. The util is gated on `import.meta.env.DEV ||
 * import.meta.env.MODE === 'test'`. In production builds the gate is `false`,
 * the test-mode branch is dead-code-eliminated by Vite, and any stray
 * `e2e_mode` localStorage flag is ignored after a one-shot console warning so
 * the real API path is the only path that runs.
 */

import type { subscriptionStore as SubscriptionStoreType } from '$lib/stores/subscriptionStore.svelte';
import {
  isTestModeActive,
  getTestModeBillingState,
  buildHydratedSnapshot
} from '$lib/utils/billingTestMode';

type SubscriptionStore = typeof SubscriptionStoreType;

/** Snapshots captured after hydration so reactive guards can restore them. */
export interface HydrationSnapshots {
  subscription: SubscriptionStore['currentSubscription'] | null;
  plans: SubscriptionStore['plans'] | null;
  billingHistory: SubscriptionStore['billingHistory'] | null;
}

/** Empty snapshots — used on the production path. */
const EMPTY_SNAPSHOTS: HydrationSnapshots = {
  subscription: null,
  plans: null,
  billingHistory: null
};

/**
 * True when the running bundle is allowed to honour the `e2e_mode`
 * localStorage flag. Vite inlines `import.meta.env.*` at build time, so this
 * collapses to a constant in production and the entire hydration branch is
 * tree-shaken out.
 */
function testHydrationAllowed(): boolean {
  return import.meta.env.DEV || import.meta.env.MODE === 'test';
}

let productionWarningEmitted = false;

/**
 * Hydrate the subscription store from localStorage when running in dev/test
 * with `e2e_mode` set. Returns the snapshots the page needs for its $effect
 * guards plus the list of fetch keys whose API calls should still run.
 *
 * On the production path this is a no-op that returns empty snapshots and
 * `skipFetch: {}` (i.e. all real API calls execute).
 */
export function hydrateBillingFromTestStorage(
  store: SubscriptionStore
): {
  snapshots: HydrationSnapshots;
  skipFetch: {
    plans?: boolean;
    subscription?: boolean;
    billingHistory?: boolean;
  };
} {
  if (!testHydrationAllowed()) {
    if (
      typeof localStorage !== 'undefined' &&
      localStorage.getItem('e2e_mode') !== null
    ) {
      if (!productionWarningEmitted) {
        productionWarningEmitted = true;
        // eslint-disable-next-line no-console
        console.warn(
          '[billing] e2e_mode flag detected in production build; ignoring and using real API.'
        );
      }
    }
    return { snapshots: EMPTY_SNAPSHOTS, skipFetch: {} };
  }

  if (!isTestModeActive()) {
    return { snapshots: EMPTY_SNAPSHOTS, skipFetch: {} };
  }

  const state = getTestModeBillingState();
  const snapshot = state ? buildHydratedSnapshot(state) : null;
  if (snapshot) {
    store.currentSubscription = snapshot.subscription;
    store.plans = snapshot.plans;
    if (snapshot.billingHistory.length > 0) {
      store.billingHistory = snapshot.billingHistory;
    }
  }

  const snapshots: HydrationSnapshots = {
    subscription: store.currentSubscription
      ? { ...store.currentSubscription }
      : null,
    plans: store.plans.length > 0 ? [...store.plans] : null,
    billingHistory:
      store.billingHistory.length > 0 ? [...store.billingHistory] : null
  };

  return {
    snapshots,
    skipFetch: {
      plans: snapshots.plans !== null,
      subscription: snapshots.subscription !== null,
      billingHistory: snapshots.billingHistory !== null
    }
  };
}
