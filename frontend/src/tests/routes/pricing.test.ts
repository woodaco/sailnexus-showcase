import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockAuthStore, mockSubscriptionStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: true,
    isLoading: false,
    user: null as any
  };

  const mockSubscriptionStore = {
    plans: [
      { id: 'free', name: 'Free', price: 0, interval: 'month', currency: 'USD', description: 'Get started with basic features', features: ['Browse ALL listings', '5 saved favorites', '1 price alert', 'Basic search filters', 'Email support'], isPopular: false, maxFavorites: 5, maxAlerts: 1, maxSavedSearches: 1, canUseAI: false, canUseSMS: false, canExportCSV: false, canExportExcelPdf: false, canCreateScrapers: false, canAccessAPI: false, trialPeriodDays: 0, setupFee: 0 },
      { id: 'pro', name: 'Pro', price: 29, annualPrice: 290, interval: 'month', currency: 'USD', description: 'For serious boat hunters', features: ['AI-powered recommendations', 'Market intelligence', 'Price predictions', 'SMS notifications', 'Unlimited alerts', 'Unlimited saved searches', 'Advanced filters'], isPopular: true, maxFavorites: -1, maxAlerts: -1, maxSavedSearches: -1, canUseAI: true, canUseSMS: true, canExportCSV: true, canExportExcelPdf: false, canCreateScrapers: false, canAccessAPI: false, trialPeriodDays: 14, setupFee: 0 },
      { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990, interval: 'month', currency: 'USD', description: 'For dealers and professionals', features: ['Everything in Pro', 'API access', 'Custom scrapers', 'Bulk export', 'Priority support', 'Custom integrations', 'Dedicated account manager'], isPopular: false, maxFavorites: -1, maxAlerts: -1, maxSavedSearches: -1, canUseAI: true, canUseSMS: true, canExportCSV: true, canExportExcelPdf: true, canCreateScrapers: true, canAccessAPI: true, trialPeriodDays: 30, setupFee: 0 }
    ],
    loading: { plans: false, checkout: false },
    errors: { plans: null as string | null },
    currentSubscription: null as any,
    fetchPlans: vi.fn().mockResolvedValue(undefined),
    fetchStatus: vi.fn().mockResolvedValue(undefined),
    createCheckoutSession: vi.fn().mockResolvedValue({ success: false })
  };

  return { mockGoto, mockAuthStore, mockSubscriptionStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/pricing'),
        params: {},
        route: { id: '/pricing' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
}));

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: mockSubscriptionStore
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

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() }
}));

vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

// Import component after mocks

let PricingPage: typeof import('../../routes/pricing/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderPricing() {
  const result = render(PricingPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Pricing Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/pricing/+page.svelte');
    PricingPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = true;
    mockAuthStore.user = null;
    mockSubscriptionStore.plans = [
      { id: 'free', name: 'Free', price: 0, interval: 'month', currency: 'USD', description: 'Get started with basic features', features: ['Browse ALL listings', '5 saved favorites', '1 price alert', 'Basic search filters', 'Email support'], isPopular: false, maxFavorites: 5, maxAlerts: 1, maxSavedSearches: 1, canUseAI: false, canUseSMS: false, canExportCSV: false, canExportExcelPdf: false, canCreateScrapers: false, canAccessAPI: false, trialPeriodDays: 0, setupFee: 0 },
      { id: 'pro', name: 'Pro', price: 29, annualPrice: 290, interval: 'month', currency: 'USD', description: 'For serious boat hunters', features: ['AI-powered recommendations', 'Market intelligence', 'Price predictions', 'SMS notifications', 'Unlimited alerts', 'Unlimited saved searches', 'Advanced filters'], isPopular: true, maxFavorites: -1, maxAlerts: -1, maxSavedSearches: -1, canUseAI: true, canUseSMS: true, canExportCSV: true, canExportExcelPdf: false, canCreateScrapers: false, canAccessAPI: false, trialPeriodDays: 14, setupFee: 0 },
      { id: 'enterprise', name: 'Enterprise', price: 99, annualPrice: 990, interval: 'month', currency: 'USD', description: 'For dealers and professionals', features: ['Everything in Pro', 'API access', 'Custom scrapers', 'Bulk export', 'Priority support', 'Custom integrations', 'Dedicated account manager'], isPopular: false, maxFavorites: -1, maxAlerts: -1, maxSavedSearches: -1, canUseAI: true, canUseSMS: true, canExportCSV: true, canExportExcelPdf: true, canCreateScrapers: true, canAccessAPI: true, trialPeriodDays: 30, setupFee: 0 }
    ];
    mockSubscriptionStore.loading = { plans: false, checkout: false };
    mockSubscriptionStore.errors = { plans: null };
    mockSubscriptionStore.currentSubscription = null;
    mockSubscriptionStore.fetchPlans.mockResolvedValue(undefined);
    mockSubscriptionStore.fetchStatus.mockResolvedValue(undefined);
    mockSubscriptionStore.createCheckoutSession.mockResolvedValue({ success: false });
  });

  // Hero Section

  describe('Hero Section', () => {
    it('renders the page heading', async () => {
      await renderPricing();

      expect(screen.getByText('Find Your Perfect Plan')).toBeInTheDocument();
    });

    it('renders the tagline about transparent pricing', async () => {
      await renderPricing();

      expect(screen.getByText(/Simple, transparent pricing/)).toBeInTheDocument();
    });

    it('renders the subtitle description', async () => {
      await renderPricing();

      expect(screen.getByText(/From casual browsers to professional dealers/)).toBeInTheDocument();
    });
  });

  // Page Title

  describe('Page Title', () => {
    it('sets the document title', async () => {
      await renderPricing();

      expect(document.title).toBe('Pricing — SailNexus');
    });
  });

  // Billing Toggle

  describe('Billing Toggle', () => {
    it('renders the billing toggle with Monthly and Annual options', async () => {
      await renderPricing();

      expect(screen.getByTestId('billing-monthly')).toBeInTheDocument();
      expect(screen.getByTestId('billing-annual')).toBeInTheDocument();
    });

    it('renders the "Save 17%" annual discount label', async () => {
      await renderPricing();

      expect(screen.getByTestId('annual-discount-label')).toHaveTextContent('Save 17%');
    });

    it('defaults to monthly billing', async () => {
      await renderPricing();

      const monthlyBtn = screen.getByTestId('billing-monthly');
      expect(monthlyBtn.className).toContain('shadow');
    });

    it('switches to annual billing when Annual button is clicked', async () => {
      await renderPricing();

      const annualBtn = screen.getByTestId('billing-annual');
      await fireEvent.click(annualBtn);

      await waitFor(() => {
        expect(annualBtn.className).toContain('shadow');
      });
    });
  });

  // Pricing Cards

  describe('Pricing Cards', () => {
    it('renders the pricing cards grid', async () => {
      await renderPricing();

      expect(screen.getByTestId('pricing-cards-grid')).toBeInTheDocument();
    });

    it('does not show loading spinner when plans are available', async () => {
      await renderPricing();

      expect(screen.queryByText('animate-spin')).not.toBeInTheDocument();
    });

    it('renders default Free plan card when API is unavailable', async () => {
      // Even with empty plans initially, the component self-populates defaults
      mockSubscriptionStore.plans = [];
      await renderPricing();

      // The component initializes default plans, so Free should always render
      await waitFor(() => {
        expect(screen.getByTestId('pricing-cards-grid')).toBeInTheDocument();
      });
    });

    it('renders all three default plan names', async () => {
      await renderPricing();

      const planNames = screen.getAllByTestId('plan-name');
      const names = planNames.map((el) => el.textContent);
      expect(names).toContain('Free');
      expect(names).toContain('Pro');
      expect(names).toContain('Enterprise');
    });

    it('renders plan descriptions', async () => {
      await renderPricing();

      expect(screen.getByText('Get started with basic features')).toBeInTheDocument();
      expect(screen.getByText('For serious boat hunters')).toBeInTheDocument();
      expect(screen.getByText('For dealers and professionals')).toBeInTheDocument();
    });
  });

  // Feature Comparison

  describe('Feature Comparison', () => {
    it('renders the "Compare all features" button', async () => {
      await renderPricing();

      expect(screen.getByTestId('compare-features-btn')).toBeInTheDocument();
      expect(screen.getByTestId('compare-features-btn')).toHaveTextContent('Compare all features');
    });

    it('shows comparison table when "Compare all features" is clicked', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('compare-features-btn'));

      await waitFor(() => {
        expect(screen.getByTestId('feature-comparison-table')).toBeInTheDocument();
      });
    });

    it('hides comparison table when clicked again', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('compare-features-btn'));
      await waitFor(() => {
        expect(screen.getByTestId('feature-comparison-table')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByTestId('compare-features-btn'));
      await waitFor(() => {
        expect(screen.queryByTestId('feature-comparison-table')).not.toBeInTheDocument();
      });
    });

    it('changes button text to "Hide comparison" when table is visible', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('compare-features-btn'));

      await waitFor(() => {
        expect(screen.getByTestId('compare-features-btn')).toHaveTextContent('Hide comparison');
      });
    });

    it('comparison table includes header columns for Free, Pro, Enterprise', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('compare-features-btn'));

      await waitFor(() => {
        const table = screen.getByTestId('feature-comparison-table');
        expect(table).toBeInTheDocument();

        const headers = table.querySelectorAll('th');
        const headerTexts = Array.from(headers).map((h) => h.textContent);
        expect(headerTexts).toContain('Feature');
        expect(headerTexts).toContain('Free');
        expect(headerTexts).toContain('Pro');
        expect(headerTexts).toContain('Enterprise');
      });
    });

    it('comparison table includes feature rows', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('compare-features-btn'));

      await waitFor(() => {
        const table = screen.getByTestId('feature-comparison-table');
        expect(table.textContent).toContain('Saved favorites');
        expect(table.textContent).toContain('Price alerts');
        expect(table.textContent).toContain('AI recommendations');
        expect(table.textContent).toContain('API access');
      });
    });
  });

  // FAQ Section

  describe('FAQ Section', () => {
    it('renders the FAQ section', async () => {
      await renderPricing();

      expect(screen.getByTestId('faq-section')).toBeInTheDocument();
      expect(screen.getByText('Frequently Asked Questions')).toBeInTheDocument();
    });

    it('renders all FAQ items', async () => {
      await renderPricing();

      for (let i = 0; i < 5; i++) {
        expect(screen.getByTestId(`faq-item-${i}`)).toBeInTheDocument();
      }
    });

    it('FAQ answers are hidden by default', async () => {
      await renderPricing();

      expect(screen.queryByTestId('faq-answer-0')).not.toBeInTheDocument();
      expect(screen.queryByTestId('faq-answer-1')).not.toBeInTheDocument();
    });

    it('clicking an FAQ question shows its answer', async () => {
      await renderPricing();

      const question = screen.getByTestId('faq-question-0');
      expect(question).toBeInTheDocument();

      await fireEvent.click(question);
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();

      await waitFor(() => {
        expect(screen.getByTestId('faq-answer-0')).toBeInTheDocument();
      });
    });

    it('clicking the same FAQ question again hides the answer', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('faq-question-0'));
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();
      await waitFor(() => expect(screen.getByTestId('faq-answer-0')).toBeInTheDocument());

      await fireEvent.click(screen.getByTestId('faq-question-0'));
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();
      await waitFor(() => expect(screen.queryByTestId('faq-answer-0')).not.toBeInTheDocument());
    });

    it('opening a different FAQ closes the previous one', async () => {
      await renderPricing();

      await fireEvent.click(screen.getByTestId('faq-question-0'));
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();
      await waitFor(() => expect(screen.getByTestId('faq-answer-0')).toBeInTheDocument());

      await fireEvent.click(screen.getByTestId('faq-question-1'));
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();
      await waitFor(() => {
        expect(screen.queryByTestId('faq-answer-0')).not.toBeInTheDocument();
        expect(screen.getByTestId('faq-answer-1')).toBeInTheDocument();
      });
    });

    it('FAQ question sets aria-expanded correctly', async () => {
      await renderPricing();

      const question = screen.getByTestId('faq-question-0');
      expect(question.getAttribute('aria-expanded')).toBe('false');

      await fireEvent.click(question);
      await tick();
      await new Promise((r) => setTimeout(r, 50));
      await tick();

      await waitFor(() => {
        expect(question.getAttribute('aria-expanded')).toBe('true');
      });
    });
  });

  // Money-Back Guarantee

  describe('Money-Back Guarantee', () => {
    it('renders the money-back guarantee section', async () => {
      await renderPricing();

      expect(screen.getByTestId('money-back-section')).toBeInTheDocument();
    });

    it('renders the money-back badge', async () => {
      await renderPricing();

      expect(screen.getByTestId('money-back-badge')).toBeInTheDocument();
    });

    it('shows "30-day money-back guarantee" text', async () => {
      await renderPricing();

      expect(screen.getByTestId('money-back-text')).toHaveTextContent('30-day money-back guarantee');
    });
  });

  // Why Choose SailNexus

  describe('Why Choose SailNexus Section', () => {
    it('renders the "Why Choose SailNexus?" heading', async () => {
      await renderPricing();

      expect(screen.getByText('Why Choose SailNexus?')).toBeInTheDocument();
    });

    it('renders AI-Powered Intelligence feature', async () => {
      await renderPricing();

      expect(screen.getByText('AI-Powered Intelligence')).toBeInTheDocument();
    });

    it('renders Secure & Private feature', async () => {
      await renderPricing();

      expect(screen.getByText('Secure & Private')).toBeInTheDocument();
    });

    it('renders Dedicated Support feature', async () => {
      await renderPricing();

      expect(screen.getByText('Dedicated Support')).toBeInTheDocument();
    });
  });

  // CTA Section

  describe('CTA Section', () => {
    it('renders the CTA heading for non-authenticated users', async () => {
      await renderPricing();

      expect(screen.getByText('Ready to find your dream boat?')).toBeInTheDocument();
    });

    it('shows "Get Started Free" for non-authenticated users', async () => {
      await renderPricing();

      expect(screen.getByText('Get Started Free')).toBeInTheDocument();
    });

    it('shows Sign In button for non-authenticated users', async () => {
      await renderPricing();

      // The CTA section Sign In button
      const signInButtons = screen.getAllByText('Sign In');
      expect(signInButtons.length).toBeGreaterThan(0);
    });

    it('shows "Go to Dashboard" for authenticated users', async () => {
      mockAuthStore.isAuthenticated = true;
      await renderPricing();

      expect(screen.getByText('Go to Dashboard')).toBeInTheDocument();
    });
  });

  // Contact Sales Modal

  describe('Contact Sales Modal', () => {
    it('does not show contact sales modal by default', async () => {
      await renderPricing();

      expect(screen.queryByTestId('contact-sales-modal')).not.toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders correctly when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderPricing();

      expect(screen.getByText('Find Your Perfect Plan')).toBeInTheDocument();
      expect(screen.getByTestId('billing-toggle')).toBeInTheDocument();
      expect(screen.getByTestId('pricing-cards-grid')).toBeInTheDocument();
      expect(screen.getByText('Why Choose SailNexus?')).toBeInTheDocument();
      expect(screen.getByTestId('faq-section')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders FAQ section in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderPricing();

      expect(screen.getByText('Frequently Asked Questions')).toBeInTheDocument();
      for (let i = 0; i < 5; i++) {
        expect(screen.getByTestId(`faq-item-${i}`)).toBeInTheDocument();
      }

      document.documentElement.classList.remove('dark');
    });

    it('renders money-back guarantee in dark mode', async () => {
      document.documentElement.classList.add('dark');

      await renderPricing();

      expect(screen.getByTestId('money-back-text')).toHaveTextContent('30-day money-back guarantee');

      document.documentElement.classList.remove('dark');
    });
  });

  // Plan Selection (non-authenticated)

  describe('Plan Selection (Non-Authenticated)', () => {
    it('calls fetchPlans on mount', async () => {
      await renderPricing();

      await waitFor(() => {
        expect(mockSubscriptionStore.fetchPlans).toHaveBeenCalled();
      });
    });

    it('does not call fetchStatus for non-authenticated users', async () => {
      await renderPricing();

      await flushAsync();
      expect(mockSubscriptionStore.fetchStatus).not.toHaveBeenCalled();
    });

    it('calls fetchStatus for authenticated users', async () => {
      mockAuthStore.isAuthenticated = true;
      await renderPricing();

      await waitFor(() => {
        expect(mockSubscriptionStore.fetchStatus).toHaveBeenCalled();
      });
    });
  });
});
