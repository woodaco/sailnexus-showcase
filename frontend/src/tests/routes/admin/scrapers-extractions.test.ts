import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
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

let mockUrl = new URL('http://localhost/admin/scrapers/extractions');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/scrapers/extractions' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

const mockUser = {
  id: 'admin-1',
  email: 'admin@sailnexus.com',
  firstName: 'Admin',
  lastName: 'User',
  roles: ['Admin'],
  subscription: { plan: 'enterprise', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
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

// Mock the ExtractionPipelineView component since it has complex store dependencies
vi.mock('$lib/components/admin/scrapers/extraction/ExtractionPipelineView.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn(),
    scoped: () => ({ info: vi.fn(), error: vi.fn(), warn: vi.fn(), debug: vi.fn(), log: vi.fn() })
  }
}));

// Tests

import ExtractionsPage from '../../../routes/admin/scrapers/extractions/+page.svelte';

describe('Admin Scrapers Extractions Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  async function renderPage() {
    const result = render(ExtractionsPage);
    await tick();
    await flushPromises();
    return result;
  }

  it('renders the page without error', async () => {
    const { container } = await renderPage();
    expect(container).toBeTruthy();
  });

  it('sets the document title correctly', async () => {
    await renderPage();
    await waitFor(() => {
      expect(document.title).toBe('Extraction pipeline — SailNexus');
    });
  });

  it('mounts the ExtractionPipelineView component', async () => {
    const { default: MockView } = await import('$lib/components/admin/scrapers/extraction/ExtractionPipelineView.svelte');
    await renderPage();
    // The component was invoked via the mock
    expect(MockView).toHaveBeenCalled();
  });

  it('renders successfully and mounts without error', async () => {
    const { container } = await renderPage();
    // The page renders -- mocked ExtractionPipelineView produces no DOM
    // but the render itself should not throw
    expect(container).toBeTruthy();
  });

  it('does not render any error state', async () => {
    const { container } = await renderPage();
    expect(container.querySelector('[data-testid="error"]')).toBeNull();
  });
});
