import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render } from '@testing-library/svelte';
import { tick } from 'svelte';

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

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/admin/database'),
        params: {}, route: { id: '/admin/database' },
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
        firstName: 'Admin', lastName: 'User', roles: ['Admin', 'SuperAdmin']
      };
    },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(true),
    hasAnyRole: vi.fn().mockReturnValue(true),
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

vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(),
      scoped: vi.fn(() => scopedLogger), api: vi.fn()
    }
  };
});

vi.mock('$lib/services/apiService', () => ({
  apiService: { get: vi.fn(), post: vi.fn(), delete: vi.fn() }
}));

vi.mock('$lib/components/ui/alert-dialog', () => ({
  Root: vi.fn(), Trigger: vi.fn(), Content: vi.fn(), Header: vi.fn(),
  Title: vi.fn(), Description: vi.fn(), Footer: vi.fn(),
  Cancel: vi.fn(), Action: vi.fn()
}));

import DatabasePage from '../../../routes/admin/database/+page.svelte';
import { apiService } from '$lib/services/apiService';

describe('Admin Database Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (apiService.get as unknown as Mockable).mockResolvedValue({
      success: true,
      data: {
        mainDatabase: {
          exists: true, boats: 100, favorites: 10, scrapers: 5,
          images: 200, priceHistory: 500
        },
        identityDatabase: { exists: true, users: 25 },
        timestamp: '2026-02-20T10:00:00Z'
      }
    });
    (apiService.post as unknown as Mockable).mockResolvedValue({ success: true, data: {} });
  });

  async function renderPage() {
    const result = render(DatabasePage);
    await tick();
    await flushPromises();
    await tick();
    return result;
  }

  it('renders without crashing', async () => {
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('shows the Database administration heading', async () => {
    await renderPage();
    // Heading lives directly in the page template (not inside a mocked component)
    const heading = document.body.textContent || '';
    expect(heading).toContain('Database administration');
  });
});
