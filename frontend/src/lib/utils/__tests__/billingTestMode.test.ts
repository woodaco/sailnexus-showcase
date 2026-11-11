vi.mock('$lib/constants/localStorage', () => ({
  LocalStorageKeys: {
    UserData: 'user_data',
    AuthToken: 'auth_token',
    RefreshToken: 'refresh_token',
  },
}));

import {
  isTestModeActive,
  getTestModeBillingState,
  setTestModeBillingState,
  clearTestModeBillingState,
  buildKnownPlans,
  buildHydratedSnapshot,
  E2E_MODE_KEY,
  type TestModeBillingState,
} from '../billingTestMode';

describe('billingTestMode', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  describe('isTestModeActive', () => {
    it('returns false when the e2e_mode flag is absent', () => {
      expect(isTestModeActive()).toBe(false);
    });

    it('returns true under vitest (env.MODE === "test") with the flag set', () => {
      // The vitest runner sets MODE === 'test', so flag-present is sufficient.
      localStorage.setItem(E2E_MODE_KEY, '1');
      expect(isTestModeActive()).toBe(true);
    });

    it('treats an empty-string flag value as present (any value, even "")', () => {
      localStorage.setItem(E2E_MODE_KEY, '');
      // The contract is `getItem(...) !== null` — an empty string still counts.
      expect(isTestModeActive()).toBe(true);
    });
  });

  describe('getTestModeBillingState', () => {
    it('returns null when no payload is stored', () => {
      expect(getTestModeBillingState()).toBeNull();
    });

    it('returns the parsed payload when stored', () => {
      localStorage.setItem(
        'user_data',
        JSON.stringify({ subscription: { plan: 'pro', status: 'active' } }),
      );
      const state = getTestModeBillingState();
      expect(state?.subscription?.plan).toBe('pro');
    });

    it('returns null on malformed JSON', () => {
      localStorage.setItem('user_data', '{not-json');
      expect(getTestModeBillingState()).toBeNull();
    });

    it('returns null when the value is empty string', () => {
      localStorage.setItem('user_data', '');
      expect(getTestModeBillingState()).toBeNull();
    });
  });

  describe('setTestModeBillingState', () => {
    it('JSON-stringifies and writes the state', () => {
      const state: TestModeBillingState = { subscription: { plan: 'enterprise' } };
      setTestModeBillingState(state);
      expect(JSON.parse(localStorage.getItem('user_data')!)).toEqual(state);
    });

    it('overwrites a prior value', () => {
      setTestModeBillingState({ subscription: { plan: 'free' } });
      setTestModeBillingState({ subscription: { plan: 'pro' } });
      const stored = getTestModeBillingState();
      expect(stored?.subscription?.plan).toBe('pro');
    });
  });

  describe('clearTestModeBillingState', () => {
    it('removes both the user_data and e2e_mode keys', () => {
      localStorage.setItem('user_data', '{"subscription":{"plan":"pro"}}');
      localStorage.setItem(E2E_MODE_KEY, '1');
      clearTestModeBillingState();
      expect(localStorage.getItem('user_data')).toBeNull();
      expect(localStorage.getItem(E2E_MODE_KEY)).toBeNull();
    });
  });

  describe('buildKnownPlans', () => {
    it('returns the documented free, pro, enterprise tuple in order', () => {
      const plans = buildKnownPlans();
      expect(plans.map((p) => p.id)).toEqual(['free', 'pro', 'enterprise']);
    });

    it('preserves the Playwright-selector ordering invariant: first 2 entries do not contain "Pro" in features', () => {
      // Documented constraint in the source: features used as preview text must
      // not collide with `button:has-text('Pro')`.
      const plans = buildKnownPlans();
      const featuresOfFirstTwoPlans = plans.flatMap((p) => p.features.slice(0, 2));
      // None of the first two visible features per plan should contain "Pro"
      for (const f of featuresOfFirstTwoPlans) {
        expect(f).not.toMatch(/Pro/);
      }
    });

    it('exposes price and feature arrays for each tier', () => {
      const plans = buildKnownPlans();
      for (const p of plans) {
        expect(typeof p.price).toBe('number');
        expect(Array.isArray(p.features)).toBe(true);
        expect(p.features.length).toBeGreaterThan(0);
      }
    });
  });

  describe('buildHydratedSnapshot', () => {
    it('returns null when state has no subscription block', () => {
      expect(buildHydratedSnapshot({})).toBeNull();
    });

    it('builds a free subscription snapshot with no invoice', () => {
      const snap = buildHydratedSnapshot({ subscription: { plan: 'free', status: 'active' } });
      expect(snap).not.toBeNull();
      expect(snap!.subscription.planId).toBe('free');
      expect(snap!.subscription.amount).toBe(0);
      expect(snap!.subscription.isActive).toBe(true);
      expect(snap!.subscription.cancelAtPeriodEnd).toBe(false);
      expect(snap!.billingHistory).toEqual([]);
    });

    it('emits a Pro snapshot with one billing history row priced at $29', () => {
      const snap = buildHydratedSnapshot({
        subscription: { plan: 'Pro', status: 'active' },
      });
      expect(snap!.subscription.planId).toBe('pro');
      expect(snap!.subscription.amount).toBe(29);
      expect(snap!.billingHistory).toHaveLength(1);
      expect(snap!.billingHistory[0].amount).toBe(29);
      expect(snap!.billingHistory[0].status).toBe('paid');
    });

    it('emits an Enterprise snapshot with $99 invoice', () => {
      const snap = buildHydratedSnapshot({
        subscription: { plan: 'Enterprise', status: 'active' },
      });
      expect(snap!.subscription.planId).toBe('enterprise');
      expect(snap!.subscription.amount).toBe(99);
      expect(snap!.billingHistory[0].amount).toBe(99);
    });

    it('carries no card data: cards are managed on the Stripe portal (S09)', () => {
      const snap = buildHydratedSnapshot({ subscription: { plan: 'pro', status: 'active' } });
      expect(Object.keys(snap!)).toEqual(['subscription', 'plans', 'billingHistory']);
    });

    it('marks subscription cancelAtPeriodEnd for cancelling/canceled/cancelled status', () => {
      for (const status of ['cancelling', 'canceled', 'cancelled']) {
        const snap = buildHydratedSnapshot({ subscription: { plan: 'pro', status } });
        expect(snap!.subscription.cancelAtPeriodEnd).toBe(true);
        expect(snap!.subscription.isActive).toBe(false);
      }
    });

    it('marks isActive=true for trialing status', () => {
      const snap = buildHydratedSnapshot({ subscription: { plan: 'pro', status: 'trialing' } });
      expect(snap!.subscription.isActive).toBe(true);
    });

    it('uses the provided nextBillingDate over the +30d default', () => {
      const date = '2030-12-31T00:00:00.000Z';
      const snap = buildHydratedSnapshot({
        subscription: { plan: 'pro', nextBillingDate: date },
      });
      expect(snap!.subscription.currentPeriodEnd).toBe(date);
    });

    it('includes the full plans catalog in the snapshot', () => {
      const snap = buildHydratedSnapshot({ subscription: { plan: 'free' } });
      expect(snap!.plans.map((p) => p.id)).toEqual(['free', 'pro', 'enterprise']);
      expect(snap!.plans.find((p) => p.id === 'pro')!.isPopular).toBe(true);
      expect(snap!.plans.find((p) => p.id === 'free')!.maxFavorites).toBe(5);
      expect(snap!.plans.find((p) => p.id === 'pro')!.maxFavorites).toBe(-1);
      expect(snap!.plans.find((p) => p.id === 'enterprise')!.canAccessAPI).toBe(true);
      expect(snap!.plans.find((p) => p.id === 'free')!.canAccessAPI).toBe(false);
    });

    it('treats unknown plan strings as free (price 0)', () => {
      const snap = buildHydratedSnapshot({
        subscription: { plan: 'mystery-tier', status: 'active' },
      });
      expect(snap!.subscription.amount).toBe(0);
    });

    it('respects an explicit cancelAtPeriodEnd: true even when status is active', () => {
      const snap = buildHydratedSnapshot({
        subscription: { plan: 'pro', status: 'active', cancelAtPeriodEnd: true },
      });
      expect(snap!.subscription.cancelAtPeriodEnd).toBe(true);
      // status is still active so isActive remains true
      expect(snap!.subscription.isActive).toBe(true);
    });
  });
});
