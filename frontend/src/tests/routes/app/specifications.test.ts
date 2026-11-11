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
        url: new URL('http://localhost/app/specifications'),
        params: {}, route: { id: '/app/specifications' },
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
        id: 'user-1', email: 'user@test.com',
        firstName: 'Test', lastName: 'User', roles: ['User']
      };
    },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    get token() { return 'mock-token'; }
  }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    searchBoats: vi.fn(),
    get: vi.fn(),
    post: vi.fn()
  }
}));

// pageEntrance imports gsap which hangs happy-dom. Replace with a no-op action.
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy: () => {} })
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/ui/Button.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/ui/Select.svelte', () => ({ default: vi.fn() }));

import SpecificationsPage from '../../../routes/app/specifications/+page.svelte';
import { apiService } from '$lib/services/apiService';

describe('App Specifications Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (apiService.searchBoats as unknown as Mockable).mockResolvedValue({
      success: true,
      data: { items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0 }
    });
    (apiService.get as unknown as Mockable).mockResolvedValue({
      success: true, data: { makes: [], hullTypes: [], rigTypes: [] }
    });
  });

  async function renderPage() {
    const result = render(SpecificationsPage);
    await tick();
    await flushPromises();
    await tick();
    return result;
  }

  it('renders without crashing', async () => {
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('sets the document title', async () => {
    await renderPage();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Specifications');
  });
});
