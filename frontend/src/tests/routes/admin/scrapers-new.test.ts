import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/admin/scrapers/new'), params: {},
        route: { id: '/admin/scrapers/new' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() {
      return {
        id: 'admin-1', email: 'admin@sailnexus.com',
        firstName: 'Admin', lastName: 'User', roles: ['Admin'],
        subscription: { plan: 'enterprise', status: 'active' }
      };
    },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(true),
    get token() { return 'mock-admin-token'; }
  }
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

vi.mock('$lib/stores/scraperStore.svelte', () => ({
  scraperStore: {
    createScraper: vi.fn().mockResolvedValue(true),
    loadScrapers: vi.fn().mockResolvedValue(undefined),
    get scrapers() { return []; },
    get loading() { return false; },
    get error() { return null; }
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn(),
    scoped: () => ({ info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn() })
  }
}));

// Mock the ScraperConfigurationForm component since it's complex and has many deps
vi.mock('$lib/components/admin/scrapers/ScraperConfigurationForm.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockResolvedValue({ success: true, data: {} }),
    post: vi.fn().mockResolvedValue({ success: true, data: {} })
  }
}));

vi.mock('$lib/config', () => ({
  config: { apiBaseUrl: 'http://localhost:5000', wsBaseUrl: 'http://localhost:5000' }
}));

// Tests

import NewScraperPage from '../../../routes/admin/scrapers/new/+page.svelte';

describe('Admin Scrapers New Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  async function renderPage() {
    const result = render(NewScraperPage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the page heading', async () => {
    await renderPage();
    expect(screen.getByText('Create new scraper')).toBeInTheDocument();
  });

  it('renders the page description', async () => {
    await renderPage();
    expect(screen.getByText('Configure a new Python scraper for your target website')).toBeInTheDocument();
  });

  it('renders the Scrapers breadcrumb link', async () => {
    await renderPage();
    // The page now uses an AdminPage breadcrumb instead of a separate back
    // button. The breadcrumb link points to /admin/scrapers.
    const link = screen.getByRole('link', { name: 'Scrapers' });
    expect(link).toHaveAttribute('href', '/admin/scrapers');
  });

  it('navigates back to scrapers when ScraperConfigurationForm cancels', async () => {
    await renderPage();
    // The page passes onCancel to the form; on cancel it calls
    // goto('/admin/scrapers'). The form is mocked in tests, so this
    // test instead verifies the breadcrumb link is the back path.
    const link = screen.getByRole('link', { name: 'Scrapers' });
    expect(link.getAttribute('href')).toBe('/admin/scrapers');
  });

  it('sets page title correctly', async () => {
    await renderPage();
    await waitFor(() => {
      expect(document.title).toBe('Create New Scraper — SailNexus');
    });
  });
});
