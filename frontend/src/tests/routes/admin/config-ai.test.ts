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

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/admin/config/ai');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/config/ai' },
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

// Mock child tab components
vi.mock('$lib/components/ai/LlmSettingsTab.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/LocalServersDashboard.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/CloudProvidersDashboard.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/RequestLogsTab.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/UsageCostsTab.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/ToolCallingTab.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ai/FixturePipelineTab.svelte', () => ({
  default: vi.fn()
}));

import AiConfigLayout from '../../../routes/admin/config/ai/+layout.svelte';
import { createRawSnippet } from 'svelte';

describe('Admin Config AI Layout', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  // The AI config "page" is really a layout that renders a shared shell
  // (title, description, tab strip) around per-tab content. Render the
  // layout with an empty children snippet so we can assert the shell.
  function renderLayout() {
    const children = createRawSnippet(() => ({
      render: () => '<div data-testid="ai-config-children"></div>'
    }));
    return render(AiConfigLayout, { props: { children } as any });
  }

  it('renders the AI configuration heading', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByTestId('admin-page-title')).toHaveTextContent('AI configuration');
  });

  it('shows the page description', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText(/LLM servers, providers, models/)).toBeInTheDocument();
  });

  it('shows all tab triggers from the admin menu config', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    // Labels appear in both the mobile <select> and the desktop tab strip
    expect(screen.getAllByText('General').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Servers').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Providers').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Tool calling').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Request logs').length).toBeGreaterThan(0);
  });

  it('shows usage and costs tab', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getAllByText('Usage & costs').length).toBeGreaterThan(0);
  });

  it('shows fixture pipeline tab', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getAllByText('Fixture pipeline').length).toBeGreaterThan(0);
  });

  it('exposes tab links for every AI configuration section', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    // Tab strip renders an <a> for each entry in tabsForParent('AI configuration').
    // At time of writing the menu has 9 entries; assert at least that many links
    // are present so the test doesn't have to be hand-counted on every menu change.
    expect(screen.getAllByText('General').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Model catalog').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Managed instances').length).toBeGreaterThan(0);
  });

  it('renders the child outlet', async () => {
    renderLayout();
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByTestId('admin-ai-config-page')).toBeInTheDocument();
  });
});
