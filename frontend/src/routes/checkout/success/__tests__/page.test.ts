import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';
import type { ApiResponse } from '$lib/services/apiService';

// Mocks

const mockGoto = vi.fn();
vi.mock('$app/navigation', () => ({ goto: mockGoto }));

// Mutable URL so tests can change search params per test
let mockUrl = new URL('http://localhost/checkout/success?session_id=cs_test_123&plan=Pro');

vi.mock('$app/stores', () => ({
  page: {
    subscribe: vi.fn((fn: (value: any) => void) => {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/checkout/success' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    })
  }
}));

const mockSubscriptionStore = {
  plans: [] as any[],
  currentSubscription: null as any,
  currentPlan: null as any,
  loading: { plans: false, subscription: false, checkout: false },
  errors: { plans: null as string | null },
  fetchPlans: vi.fn().mockResolvedValue(undefined),
  fetchStatus: vi.fn().mockResolvedValue(undefined),
  fetchUsage: vi.fn().mockResolvedValue(undefined),
  invalidate: vi.fn(),
  createCheckoutSession: vi.fn().mockResolvedValue({ success: false }),
  reset: vi.fn()
};

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: mockSubscriptionStore
}));

const mockAuthStore = {
  isAuthenticated: true,
  user: { id: '1', email: 'test@test.com', subscription: { plan: 'Pro' } },
  isAdmin: vi.fn().mockReturnValue(false)
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
}));

// S07: a short backoff so the poll runs its whole bound inside a test (8 calls, ~16 ms).
vi.mock('$lib/utils/checkoutVerification', async (importOriginal) => ({
  ...(await importOriginal<typeof import('$lib/utils/checkoutVerification')>()),
  VERIFY_BACKOFF_MS: [2, 2, 2, 2, 2, 2, 2]
}));

type CheckoutVerification = import('$lib/utils/checkoutVerification').CheckoutVerification;

// apiService.get is the server-side verify call the page makes onMount before
// rendering the success state. Default: a successful "pro"/"active" verification.
const mockApiGet =
  vi.fn<(url: string) => Promise<ApiResponse<CheckoutVerification>>>();

function verificationResponse(
  overrides: Partial<CheckoutVerification> = {}
): ApiResponse<CheckoutVerification> {
  return {
    success: true,
    data: {
      sessionId: 'cs_test_123',
      state: 'confirmed',
      planId: 'pro',
      status: 'active',
      currentPeriodEnd: '2026-12-31T00:00:00Z',
      stripeSubscriptionId: 'sub_123',
      ...overrides
    }
  };
}

vi.mock('$lib/services/apiService', () => ({
  // The page imports the default export and calls `.get(...)`.
  default: { get: (url: string) => mockApiGet(url) }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

// Helpers

// Pre-loaded module reference (avoids cold-start compilation timeout)
let SuccessPage: typeof import('../+page.svelte').default;

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderSuccessPage() {
  const result = render(SuccessPage);
  await flushAsync();
  return result;
}

// Tests

describe('Checkout Success Page', () => {
  beforeAll(async () => {
    const mod = await import('../+page.svelte');
    SuccessPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/checkout/success?session_id=cs_test_123&plan=Pro');
    mockSubscriptionStore.plans = [];
    mockSubscriptionStore.currentSubscription = null;
    mockSubscriptionStore.currentPlan = null;
    mockSubscriptionStore.loading = { plans: false, subscription: false, checkout: false };
    mockSubscriptionStore.errors = { plans: null };
    mockSubscriptionStore.fetchStatus.mockResolvedValue(undefined);
    mockSubscriptionStore.fetchUsage.mockResolvedValue(undefined);
    mockAuthStore.isAuthenticated = true;
    mockAuthStore.user = { id: '1', email: 'test@test.com', subscription: { plan: 'Pro' } };
    mockGoto.mockClear();
    // Default: verify-session succeeds with a "pro"/"active" subscription.
    mockApiGet.mockResolvedValue(verificationResponse());
    localStorage.clear();
  });

  // Loading State

  describe('loading state', () => {
    it('shows loading spinner initially while verification is pending', async () => {
      // Make the verify call hang so loading stays true.
      mockApiGet.mockReturnValue(new Promise(() => {}));

      render(SuccessPage);
      await tick();

      expect(screen.getByText('Verifying your subscription...')).toBeInTheDocument();
    });
  });

  // Success State

  describe('success state', () => {
    it('renders success heading from the verified plan', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
    });

    it('calls verify-session with the URL session_id', async () => {
      mockUrl = new URL('http://localhost/checkout/success?session_id=cs_abc');
      await renderSuccessPage();

      await waitFor(() => {
        expect(mockApiGet).toHaveBeenCalledWith('/api/billing/verify-session/cs_abc');
      });
    });

    it('derives the plan name from the verified planId, not the URL', async () => {
      // URL says Pro, but the server verifies "enterprise" — verification wins.
      mockUrl = new URL('http://localhost/checkout/success?session_id=cs_123&plan=Pro');
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'enterprise' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Enterprise!/)).toBeInTheDocument();
      });
    });

    it('displays the verified status badge', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ status: 'active' }));
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Active')).toBeInTheDocument();
      });
    });

    it('displays the subscription activated description', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Subscription activated/)).toBeInTheDocument();
      });
    });

    it('makes no proration claim: a new checkout is a new subscription', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
      expect(screen.queryByTestId('prorated-info')).not.toBeInTheDocument();
      expect(screen.queryByText(/prorated/i)).not.toBeInTheDocument();
    });

    it('points to the Billing page for the receipt instead of promising an email', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/receipt and invoices are available on the Billing page/)).toBeInTheDocument();
      });
      expect(screen.queryByText(/receipt has been sent to your email/)).not.toBeInTheDocument();
    });

    it('says the trial started when the recorded row is trialing', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ status: 'trialing' }));
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Your Pro trial has started!/)).toBeInTheDocument();
        expect(screen.getByText('Trialing')).toBeInTheDocument();
      });
    });

    it('renders "Go to Dashboard" button', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Go to Dashboard')).toBeInTheDocument();
      });
    });

    it('renders "View Billing" button', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('View Billing')).toBeInTheDocument();
      });
    });
  });

  // Plan Name Derivation (from the verified planId)

  describe('plan name derivation', () => {
    it('maps the "pro" planId slug to a "Pro" display name', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'pro' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
    });

    it('maps the "enterprise" planId slug to an "Enterprise" display name', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'enterprise' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Enterprise!/)).toBeInTheDocument();
      });
    });

    it('maps the "basic" planId slug to a "Basic" display name', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'basic' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Basic!/)).toBeInTheDocument();
      });
    });

    it('capitalises an unknown planId slug', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'navigator' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Navigator!/)).toBeInTheDocument();
      });
    });
  });

  // Plan Features

  describe('plan features', () => {
    it('shows features from store currentPlan when available', async () => {
      mockSubscriptionStore.currentPlan = {
        id: 'pro',
        name: 'Pro',
        features: ['Unlimited favorites', 'Unlimited alerts', 'AI recommendations']
      };

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Unlimited favorites')).toBeInTheDocument();
        expect(screen.getByText('Unlimited alerts')).toBeInTheDocument();
        expect(screen.getByText('AI recommendations')).toBeInTheDocument();
      });
    });

    it('shows known Pro features when store has no features', async () => {
      mockSubscriptionStore.currentPlan = null;
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'pro' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Unlimited favorites')).toBeInTheDocument();
        expect(screen.getByText('Unlimited alerts')).toBeInTheDocument();
      });
    });

    it('shows known Enterprise features for the Enterprise plan', async () => {
      mockSubscriptionStore.currentPlan = null;
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'enterprise' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Everything in Pro')).toBeInTheDocument();
        expect(screen.getByText('API access')).toBeInTheDocument();
      });
    });

    it('shows "What\'s included:" heading when features are present', async () => {
      mockSubscriptionStore.currentPlan = null;
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'pro' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText("What's included:")).toBeInTheDocument();
      });
    });
  });

  // Error State

  describe('error state', () => {
    it('shows error when no session_id is provided', async () => {
      mockUrl = new URL('http://localhost/checkout/success');

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Something went wrong')).toBeInTheDocument();
        expect(screen.getByText(/Invalid checkout session/)).toBeInTheDocument();
      });
      // Verification is never attempted without a session id.
      expect(mockApiGet).not.toHaveBeenCalled();
    });

    it('shows error when verify-session returns an unsuccessful envelope', async () => {
      mockApiGet.mockResolvedValue({
        success: false,
        error: 'That checkout session could not be verified.'
      } as ApiResponse<CheckoutVerification>);

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Something went wrong')).toBeInTheDocument();
        expect(
          screen.getByText('That checkout session could not be verified.')
        ).toBeInTheDocument();
      });
      // No fake success render on a failed verification.
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
    });

    it('shows error when verify-session succeeds but carries no data', async () => {
      mockApiGet.mockResolvedValue({
        success: true,
        data: undefined
      } as unknown as ApiResponse<CheckoutVerification>); // partial: success without data

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Something went wrong')).toBeInTheDocument();
        expect(screen.getByText(/could not verify your subscription/)).toBeInTheDocument();
      });
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
    });

    it('shows error when the verify call throws', async () => {
      mockApiGet.mockRejectedValue(new Error('Network unreachable'));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Something went wrong')).toBeInTheDocument();
        expect(screen.getByText('Network unreachable')).toBeInTheDocument();
      });
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
    });

    it('shows "Back to Pricing" button on error', async () => {
      mockUrl = new URL('http://localhost/checkout/success');

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Back to Pricing')).toBeInTheDocument();
      });
    });

    it('shows "Contact Support" button on error', async () => {
      mockUrl = new URL('http://localhost/checkout/success');

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Contact Support')).toBeInTheDocument();
      });
    });

    it('"Back to Pricing" navigates to /pricing', async () => {
      mockUrl = new URL('http://localhost/checkout/success');
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Back to Pricing')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Back to Pricing'));
      expect(mockGoto).toHaveBeenCalledWith('/pricing');
    });

    it('"Contact Support" navigates to /support', async () => {
      mockUrl = new URL('http://localhost/checkout/success');
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Contact Support')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Contact Support'));
      expect(mockGoto).toHaveBeenCalledWith('/support');
    });
  });

  // Navigation Buttons

  describe('navigation buttons', () => {
    it('"Go to Dashboard" navigates to /app', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Go to Dashboard')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('Go to Dashboard'));
      expect(mockGoto).toHaveBeenCalledWith('/app');
    });

    it('"View Billing" navigates to /app/billing', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('View Billing')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByText('View Billing'));
      expect(mockGoto).toHaveBeenCalledWith('/app/billing');
    });
  });

  // onMount Behavior

  describe('onMount behavior', () => {
    it('verifies the session before refreshing subscription state', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(mockApiGet).toHaveBeenCalledWith('/api/billing/verify-session/cs_test_123');
      });
    });

    it('calls fetchStatus after a successful verification', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(mockSubscriptionStore.fetchStatus).toHaveBeenCalled();
      });
    });

    it('calls fetchUsage after a successful verification', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(mockSubscriptionStore.fetchUsage).toHaveBeenCalled();
      });
    });

    it('does not verify or refresh state when session_id is missing', async () => {
      mockUrl = new URL('http://localhost/checkout/success');

      await renderSuccessPage();
      await tick();

      expect(mockApiGet).not.toHaveBeenCalled();
      expect(mockSubscriptionStore.fetchStatus).not.toHaveBeenCalled();
      expect(mockSubscriptionStore.fetchUsage).not.toHaveBeenCalled();
    });

    it('does not refresh subscription state when verification fails', async () => {
      mockApiGet.mockResolvedValue({
        success: false,
        error: 'forged'
      } as ApiResponse<CheckoutVerification>);

      await renderSuccessPage();
      await tick();

      expect(mockSubscriptionStore.fetchStatus).not.toHaveBeenCalled();
      expect(mockSubscriptionStore.fetchUsage).not.toHaveBeenCalled();
    });

    it('redirects unauthenticated users without localStorage data to login', async () => {
      mockAuthStore.isAuthenticated = false;
      localStorage.clear();

      await renderSuccessPage();
      await tick();

      expect(mockGoto).toHaveBeenCalledWith(expect.stringContaining('/login'));
    });

    it('does not redirect unauthenticated users who have localStorage user_data', async () => {
      mockAuthStore.isAuthenticated = false;
      localStorage.setItem('user_data', JSON.stringify({ id: '1', subscription: { plan: 'Pro' } }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
    });

    it('still shows success even when the post-verify refresh calls fail', async () => {
      mockSubscriptionStore.fetchStatus.mockRejectedValue(new Error('API down'));
      mockSubscriptionStore.fetchUsage.mockRejectedValue(new Error('API down'));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
    });
  });

  // S07 (FIND-099): pending → poll → confirmed / activating / duplicate

  describe('webhook not landed yet (pending)', () => {
    function pending(planId = 'enterprise') {
      return verificationResponse({ state: 'pending', planId, status: 'pending', currentPeriodEnd: null, stripeSubscriptionId: null });
    }

    it('polls while pending and celebrates only once the server confirms', async () => {
      mockApiGet
        .mockResolvedValueOnce(pending())
        .mockResolvedValueOnce(pending())
        .mockResolvedValue(verificationResponse({ planId: 'enterprise' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Enterprise!/)).toBeInTheDocument();
      });
      expect(mockApiGet).toHaveBeenCalledTimes(3);
      expect(mockSubscriptionStore.fetchStatus).toHaveBeenCalledTimes(1);
    });

    it('while pending, says payment received and names the plan being activated — no success claim', async () => {
      let resolveSecond!: (v: ApiResponse<CheckoutVerification>) => void;
      mockApiGet
        .mockResolvedValueOnce(pending('enterprise'))
        .mockReturnValueOnce(new Promise((r) => { resolveSecond = r; }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('Payment received')).toBeInTheDocument();
        expect(screen.getByText(/activating your Enterprise subscription/)).toBeInTheDocument();
      });
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
      expect(screen.queryByText('Something went wrong')).not.toBeInTheDocument();
      expect(mockSubscriptionStore.fetchStatus).not.toHaveBeenCalled();
      resolveSecond(verificationResponse({ planId: 'enterprise' }));
    });

    it('stops at the bound and says the payment was received and the plan is activating', async () => {
      mockApiGet.mockResolvedValue(pending('pro'));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/still being activated/)).toBeInTheDocument();
      });
      expect(mockApiGet).toHaveBeenCalledTimes(8); // 1 + one per backoff step, then it stops
      expect(screen.getByText('Payment received')).toBeInTheDocument();
      expect(screen.getByText(/you don't need to pay again/)).toBeInTheDocument();
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
      expect(screen.queryByText('Something went wrong')).not.toBeInTheDocument();
      expect(document.title).toBe('Activating Subscription — SailNexus');
    });

    it('"Check again" after the bound polls again and can confirm', async () => {
      mockApiGet.mockResolvedValue(pending('pro'));
      await renderSuccessPage();
      await waitFor(() => {
        expect(screen.getByText('Check again')).toBeInTheDocument();
      });

      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'pro' }));
      await fireEvent.click(screen.getByText('Check again'));

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
    });

    it('"Check again" whose calls fail stays on "Payment received", never "Something went wrong"', async () => {
      mockApiGet.mockResolvedValue(pending('pro'));
      await renderSuccessPage();
      await waitFor(() => {
        expect(screen.getByText('Check again')).toBeInTheDocument();
      });

      mockApiGet.mockReset();
      mockApiGet
        .mockRejectedValueOnce(new Error('network blip'))
        .mockResolvedValue({ success: false, error: 'Service unavailable' });
      await fireEvent.click(screen.getByText('Check again'));

      await waitFor(() => {
        expect(screen.getByText(/still being activated/)).toBeInTheDocument();
        expect(screen.getByText('Check again')).toBeInTheDocument();
      });
      expect(mockApiGet).toHaveBeenCalledTimes(8);
      expect(screen.getByText('Payment received')).toBeInTheDocument();
      expect(screen.getByText(/activating|still being activated/)).toBeInTheDocument();
      expect(screen.queryByText('Something went wrong')).not.toBeInTheDocument();
      expect(screen.queryByText('network blip')).not.toBeInTheDocument();
      expect(screen.queryByText('Service unavailable')).not.toBeInTheDocument();
    });

    it('a transient failure after a pending answer keeps polling instead of showing an error', async () => {
      mockApiGet
        .mockResolvedValueOnce(pending('pro'))
        .mockRejectedValueOnce(new Error('blip'))
        .mockResolvedValue(verificationResponse({ planId: 'pro' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Pro!/)).toBeInTheDocument();
      });
      expect(screen.queryByText('blip')).not.toBeInTheDocument();
    });

    it('ignores a ?plan= URL parameter: the plan shown is the server\'s', async () => {
      mockUrl = new URL('http://localhost/checkout/success?session_id=cs_test_123&plan=Enterprise');
      mockApiGet.mockResolvedValue(verificationResponse({ planId: 'basic' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText(/Successfully upgraded to Basic!/)).toBeInTheDocument();
      });
      expect(screen.queryByText(/Enterprise/)).not.toBeInTheDocument();
    });
  });

  describe('duplicate checkout', () => {
    it('says the existing plan was kept and the new subscription credited — no upgrade claim', async () => {
      mockApiGet.mockResolvedValue(verificationResponse({ state: 'duplicate', planId: 'pro' }));

      await renderSuccessPage();

      await waitFor(() => {
        expect(screen.getByText('You already have the Pro plan')).toBeInTheDocument();
        expect(screen.getByText(/credited back to your account/)).toBeInTheDocument();
      });
      expect(screen.queryByText(/Successfully upgraded/)).not.toBeInTheDocument();
      expect(mockSubscriptionStore.fetchStatus).toHaveBeenCalled();
    });
  });

  // Page Metadata

  describe('page metadata', () => {
    it('sets the confirmed page title on success', async () => {
      await renderSuccessPage();

      await waitFor(() => {
        expect(document.title).toBe('Subscription Confirmed — SailNexus');
      });
    });

    it('sets the issue page title on error', async () => {
      mockUrl = new URL('http://localhost/checkout/success');

      await renderSuccessPage();

      await waitFor(() => {
        expect(document.title).toBe('Checkout Issue — SailNexus');
      });
    });
  });
});
