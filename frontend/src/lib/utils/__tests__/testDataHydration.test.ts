import { hydrateBillingFromTestStorage } from '../testDataHydration';

// Minimal subscription-store stub matching the surface hydrateBillingFromTestStorage uses.
function makeStore() {
  // Intentional partial fixture: only the fields hydrateBillingFromTestStorage
  // touches are populated, cast through unknown to the full store type.
  return {
    currentSubscription: null,
    plans: [],
    billingHistory: [],
  } as unknown as Parameters<typeof hydrateBillingFromTestStorage>[0];
}

describe('hydrateBillingFromTestStorage', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('returns empty snapshots and skipFetch={} when e2e_mode is not set (test branch but no flag)', () => {
    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);
    expect(result.snapshots).toEqual({
      subscription: null,
      plans: null,
      billingHistory: null,
    });
    expect(result.skipFetch).toEqual({});
    // Store is untouched
    expect(store.currentSubscription).toBeNull();
    expect(store.plans).toEqual([]);
  });

  it('returns empty snapshots when e2e_mode is set but no user_data payload exists', () => {
    localStorage.setItem('e2e_mode', '1');
    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);
    expect(result.snapshots.subscription).toBeNull();
    // Test-mode branch was entered, so skipFetch is populated with explicit
    // false values for each key (no API calls are skipped — there was nothing
    // to hydrate from).
    expect(result.skipFetch).toEqual({
      plans: false,
      subscription: false,
      billingHistory: false,
    });
  });

  it('hydrates the store and reports skipFetch=true for the populated keys (Pro plan)', () => {
    localStorage.setItem('e2e_mode', '1');
    localStorage.setItem(
      'user_data',
      JSON.stringify({
        subscription: { plan: 'Pro', status: 'active' },
      }),
    );

    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);

    // Snapshots reflect the hydrated state (deep-cloned so the page can use
    // them as $effect baselines without sharing references with the store).
    expect(result.snapshots.subscription).not.toBeNull();
    expect(result.snapshots.subscription?.planId).toBe('pro');
    expect(result.snapshots.plans).not.toBeNull();
    expect(result.snapshots.plans?.length).toBe(3);
    expect('paymentMethods' in result.snapshots).toBe(false);
    expect(result.snapshots.billingHistory).not.toBeNull();
    expect(result.snapshots.billingHistory?.length).toBe(1);

    // skipFetch matches what was populated
    expect(result.skipFetch).toEqual({
      plans: true,
      subscription: true,
      billingHistory: true,
    });

    // Store was actually written through
    expect(store.currentSubscription?.planId).toBe('pro');
    expect(store.plans.length).toBe(3);
  });

  it('billingHistory is hydrated for a paid plan', () => {
    localStorage.setItem('e2e_mode', '1');
    localStorage.setItem(
      'user_data',
      JSON.stringify({ subscription: { plan: 'Pro', status: 'active' } }),
    );

    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);

    // billingHistory still gets a row because plan != free
    expect(result.skipFetch.billingHistory).toBe(true);
  });

  it('skipFetch.billingHistory is false for the free plan (no invoice generated)', () => {
    localStorage.setItem('e2e_mode', '1');
    localStorage.setItem(
      'user_data',
      JSON.stringify({ subscription: { plan: 'free', status: 'active' } }),
    );

    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);

    expect(result.snapshots.billingHistory).toBeNull();
    expect(result.skipFetch.billingHistory).toBe(false);
    expect(result.skipFetch.subscription).toBe(true);
    expect(result.skipFetch.plans).toBe(true);
  });

  it('returns deep-cloned snapshots so reactive baselines do not share refs with the store', () => {
    localStorage.setItem('e2e_mode', '1');
    localStorage.setItem(
      'user_data',
      JSON.stringify({
        subscription: { plan: 'Pro', status: 'active' },
      }),
    );
    const store = makeStore();
    const result = hydrateBillingFromTestStorage(store);

    expect(result.snapshots.subscription).not.toBe(store.currentSubscription);
    expect(result.snapshots.plans).not.toBe(store.plans);
    expect(result.snapshots.billingHistory).not.toBe(store.billingHistory);
  });

  it('does not mutate the store when hydration produces no snapshot (malformed payload)', () => {
    localStorage.setItem('e2e_mode', '1');
    localStorage.setItem('user_data', '{not-json');

    const store = makeStore();
    const before = { ...store };
    const result = hydrateBillingFromTestStorage(store);

    expect(result.snapshots.subscription).toBeNull();
    expect(store.currentSubscription).toBe(before.currentSubscription);
    expect(store.plans).toEqual(before.plans);
  });
});
