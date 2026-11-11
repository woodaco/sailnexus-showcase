import { vi, describe, it, expect, beforeAll } from 'vitest';
import { render } from '@testing-library/svelte';
import { tick } from 'svelte';

function stableHtml(container: HTMLElement): string {
  let html = container.innerHTML;
  html = html.replace(/\bs-[A-Za-z0-9_-]{6,}\b/g, 's-HASH');
  html = html.replace(/\bsvelte-[a-z0-9]+\b/g, 'svelte-HASH');
  html = html.replace(/\b(bits|radix|melt)-[A-Za-z0-9_-]{4,}\b/g, '$1-ID');
  html = html.replace(/\b(select|combobox|tooltip|popover|dialog|listbox|menu|tabs|accordion|toast|switch|radio|checkbox)-[A-Za-z0-9_-]{4,}\b/g, '$1-ID');
  html = html.replace(
    /(id|aria-controls|aria-labelledby|aria-describedby|for)="([^"]*?)([0-9a-f]{6,})"/g,
    (_m, attr, prefix) => `${attr}="${prefix}HASH"`
  );
  html = html.replace(/\s*data-svelte-h="[^"]*"/g, '');
  html = html.replace(/\s+/g, ' ').trim();
  return html;
}

const { mockAuthStore, mockSubscriptionStore } = vi.hoisted(() => ({
  mockAuthStore: {
    isAuthenticated: false,
    isReady: true,
    isLoading: false,
    user: null as any
  },
  mockSubscriptionStore: {
    plans: [
      {
        id: 'free',
        name: 'Free',
        price: 0,
        interval: 'month',
        currency: 'USD',
        description: 'Get started with basic features',
        features: ['Browse ALL listings', '5 saved favorites'],
        isPopular: false,
        maxFavorites: 5,
        maxAlerts: 1,
        maxSavedSearches: 1,
        canUseAI: false,
        canUseSMS: false,
        canExportCSV: false,
        canExportExcelPdf: false,
        canCreateScrapers: false,
        canAccessAPI: false,
        trialPeriodDays: 0,
        setupFee: 0
      },
      {
        id: 'pro',
        name: 'Pro',
        price: 29,
        annualPrice: 290,
        interval: 'month',
        currency: 'USD',
        description: 'For serious boat hunters',
        features: ['AI-powered recommendations', 'Unlimited alerts'],
        isPopular: true,
        maxFavorites: -1,
        maxAlerts: -1,
        maxSavedSearches: -1,
        canUseAI: true,
        canUseSMS: true,
        canExportCSV: true,
        canExportExcelPdf: false,
        canCreateScrapers: false,
        canAccessAPI: false,
        trialPeriodDays: 14,
        setupFee: 0
      }
    ],
    loading: { plans: false, checkout: false },
    errors: { plans: null as string | null },
    currentSubscription: null as any,
    fetchPlans: vi.fn().mockResolvedValue(undefined),
    fetchStatus: vi.fn().mockResolvedValue(undefined),
    createCheckoutSession: vi.fn().mockResolvedValue({ success: false })
  }
}));

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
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
vi.mock('$lib/stores/authStore.svelte', () => ({ authStore: mockAuthStore }));
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({ subscriptionStore: mockSubscriptionStore }));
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
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockResolvedValue({ data: null }),
    post: vi.fn().mockResolvedValue({ data: null }),
    put: vi.fn().mockResolvedValue({ data: null }),
    delete: vi.fn().mockResolvedValue({ data: null })
  }
}));

let PricingPage: typeof import('../../../routes/pricing/+page.svelte').default;

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

describe('Snapshot: /pricing', () => {
  beforeAll(async () => {
    const mod = await import('../../../routes/pricing/+page.svelte');
    PricingPage = mod.default;
  }, 60000);

  it('renders happy path stably', async () => {
    const { container } = render(PricingPage);
    await flushAsync();
    expect(stableHtml(container)).toMatchSnapshot();
  });
});
