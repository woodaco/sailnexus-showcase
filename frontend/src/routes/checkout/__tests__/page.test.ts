/**
 * S03 (FIND-083): the checkout page never starts a second subscription. When the
 * server answers 409 SUBSCRIPTION_EXISTS it routes to plan change on Billing.
 * S06 (FIND-107): a 503 BILLING_UNAVAILABLE renders the order summary with a
 * billing-unavailable notice; the state is keyed on the code, not message text.
 */
import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';

const mockGoto = vi.fn();
vi.mock('$app/navigation', () => ({ goto: mockGoto }));

let mockUrl = new URL('http://localhost/checkout?plan=enterprise');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({ url: mockUrl, params: {}, route: { id: '/checkout' }, status: 200, error: null, data: {}, form: null });
      return () => {};
    }
  }
}));

vi.mock('$lib/config', () => ({
  config: { stripePublishableKey: 'pk_test_checkout', apiUrl: '', isDev: true, isProd: false, mode: 'test' }
}));

const plans = [
  { id: 'free', name: 'Free', price: 0, annualPrice: null },
  { id: 'pro', name: 'Pro', price: 29, annualPrice: 290 },
  { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990 }
];

const mockSubscriptionStore = {
  plans: [] as any[],
  currentSubscription: null as any,
  fetchPlans: vi.fn(),
  fetchStatus: vi.fn(),
  createCheckoutSession: vi.fn()
};
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({ subscriptionStore: mockSubscriptionStore }));

const mockAuthStore = { isAuthenticated: true };
vi.mock('$lib/stores/authStore.svelte', () => ({ authStore: mockAuthStore }));

let CheckoutPage: typeof import('../+page.svelte').default;

async function flushAsync() {
  for (let i = 0; i < 3; i++) {
    await tick();
    await new Promise((r) => setTimeout(r, 0));
  }
}

function setUrl(href: string) {
  mockUrl = new URL(href);
  window.history.replaceState({}, '', `${mockUrl.pathname}${mockUrl.search}`);
}

describe('Checkout page', () => {
  beforeAll(async () => {
    CheckoutPage = (await import('../+page.svelte')).default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    setUrl('http://localhost/checkout?plan=enterprise');
    mockSubscriptionStore.plans = plans;
    mockSubscriptionStore.currentSubscription = null;
    mockSubscriptionStore.fetchPlans.mockResolvedValue(undefined);
    mockSubscriptionStore.fetchStatus.mockResolvedValue(undefined);
    mockAuthStore.isAuthenticated = true;
  });

  it('redirects to Stripe when a session is created', async () => {
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: true, url: 'https://checkout.stripe.test/c/pay/cs_1' });
    const realLocation = window.location;
    const original = realLocation.href;
    const assigned: string[] = [];
    Object.defineProperty(window, 'location', {
      configurable: true,
      value: { ...realLocation, search: '?plan=enterprise', set href(v: string) { assigned.push(v); }, get href() { return original; } }
    });
    try {
      render(CheckoutPage);
      await flushAsync();

      expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('enterprise', 'month');
      expect(assigned).toEqual(['https://checkout.stripe.test/c/pay/cs_1']);
      expect(mockGoto).not.toHaveBeenCalled();
    } finally {
      Object.defineProperty(window, 'location', { configurable: true, value: realLocation });
    }
  });

  it('routes SUBSCRIPTION_EXISTS to plan change on Billing instead of a second checkout', async () => {
    mockSubscriptionStore.currentSubscription = { planId: 'pro', status: 'active' };
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({
      success: false,
      error: 'You already have a pro subscription (active).',
      code: 'SUBSCRIPTION_EXISTS',
      existing: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' }
    });

    render(CheckoutPage);
    await flushAsync();

    expect(mockGoto).toHaveBeenCalledWith('/app/billing?change_plan=enterprise&billing=monthly', { replaceState: true });
    expect(screen.queryByText('Checkout Unavailable')).not.toBeInTheDocument();
  });

  it('S05: checks out ?billing=annual on the annual interval', async () => {
    setUrl('http://localhost/checkout?plan=pro&billing=annual');
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false, error: 'boom', code: 'INTERNAL_ERROR' });

    render(CheckoutPage);
    await flushAsync();

    expect(mockSubscriptionStore.createCheckoutSession).toHaveBeenCalledWith('pro', 'year');
  });

  it('S05: the no-Stripe order summary quotes the catalog annual price', async () => {
    setUrl('http://localhost/checkout?plan=enterprise&billing=annual');
    mockAuthStore.isAuthenticated = false;

    render(CheckoutPage);
    await flushAsync();

    expect(mockSubscriptionStore.createCheckoutSession).not.toHaveBeenCalled();
    expect(screen.getByTestId('billing-period')).toHaveTextContent('Billed annually');
    expect(screen.getByTestId('plan-price')).toHaveTextContent('$990');
  });

  it('shows the unavailable state for other failures', async () => {
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false, error: 'Failed to create checkout session', code: 'INTERNAL_ERROR' });

    render(CheckoutPage);
    await flushAsync();

    expect(mockGoto).not.toHaveBeenCalled();
    expect(screen.getByText('Checkout Unavailable')).toBeInTheDocument();
  });

  it('S06: BILLING_UNAVAILABLE shows the order summary and says billing is unavailable', async () => {
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({
      success: false,
      error: 'Billing is unavailable right now: payments are not configured on this server. Nothing has been charged.',
      code: 'BILLING_UNAVAILABLE'
    });

    render(CheckoutPage);
    await flushAsync();

    expect(screen.getByTestId('order-summary')).toBeInTheDocument();
    expect(screen.getByTestId('plan-name')).toHaveTextContent('Enterprise');
    expect(screen.getByTestId('billing-unavailable')).toHaveTextContent('Nothing has been charged');
    expect(screen.queryByText('Checkout Unavailable')).not.toBeInTheDocument();
  });

  it('S06: a "not configured" message without the code is a real failure, not billing-unavailable', async () => {
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false, error: 'Stripe not configured' });

    render(CheckoutPage);
    await flushAsync();

    expect(screen.getByText('Checkout Unavailable')).toBeInTheDocument();
    expect(screen.queryByTestId('billing-unavailable')).not.toBeInTheDocument();
  });

  it('S06: an anonymous preview with Stripe configured shows no billing-unavailable notice', async () => {
    mockAuthStore.isAuthenticated = false;

    render(CheckoutPage);
    await flushAsync();

    expect(screen.getByTestId('order-summary')).toBeInTheDocument();
    expect(screen.queryByTestId('billing-unavailable')).not.toBeInTheDocument();
  });
});
