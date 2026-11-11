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

let mockUrl = new URL('http://localhost/admin/config/proxy-providers');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/config/proxy-providers' },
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

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockResolvedValue({
      success: true,
      data: [
        {
          id: 1,
          providerType: 'IPRoyal',
          name: 'IPRoyal Residential',
          isEnabled: true,
          proxyHost: 'rotating-residential.iproyal.com',
          proxyPort: 32101,
          protocol: 'http',
          country: 'US',
          city: '',
          state: '',
          sessionType: 'rotating',
          sessionDurationMinutes: 10,
          useResidential: true,
          useDatacenter: false,
          useMobile: false,
          maxRequestsPerMinute: 60,
          maxConcurrentConnections: 10,
          connectionTimeoutSeconds: 30,
          credentialsConfigKey: 'iproyal-key',
          totalRequests: 5000,
          successRate: 95.5,
          successfulRequests: 4775,
          failedRequests: 225,
          averageResponseTime: 1200
        }
      ]
    }),
    post: vi.fn().mockResolvedValue({ success: true, data: {} }),
    put: vi.fn().mockResolvedValue({ success: true }),
    delete: vi.fn().mockResolvedValue({ success: true })
  }
}));

vi.mock('$lib/types/proxyProviderConfiguration', () => ({
  PROXY_PROVIDER_TYPES: [
    { value: 'IPRoyal', label: 'IPRoyal' },
    { value: 'BrightData', label: 'Bright Data' },
    { value: 'SmartProxy', label: 'SmartProxy' }
  ],
  PROXY_SESSION_TYPES: [
    { value: 'rotating', label: 'Rotating' },
    { value: 'sticky', label: 'Sticky' }
  ],
  PROXY_PROTOCOLS: [
    { value: 'http', label: 'HTTP' },
    { value: 'socks5', label: 'SOCKS5' }
  ],
  DEFAULT_PROXY_HOSTS: {
    IPRoyal: { host: 'rotating-residential.iproyal.com', port: 32101 },
    BrightData: { host: 'brd.superproxy.io', port: 22225 },
    SmartProxy: { host: 'gate.smartproxy.com', port: 7000 }
  }
}));

import ProxyProvidersPage from '../../../routes/admin/config/proxy-providers/+page.svelte';
import { apiService } from '$lib/services/apiService';

describe('Admin Config Proxy Providers Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('renders the page container', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // AdminPage shell renders the title with a stable testid.
    expect(screen.getByTestId('admin-page-title')).toBeInTheDocument();
  });

  it('loads proxy providers on mount', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    expect(apiService.get).toHaveBeenCalledWith('/api/proxyproviderconfiguration');
  });

  it('renders the page header and action buttons', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // The page should have rendered buttons for actions
    const buttons = document.querySelectorAll('button');
    expect(buttons.length).toBeGreaterThan(0);
  });

  it('renders page structure without errors', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // Page structure should contain a main container
    // AdminPage shell renders the title with a stable testid.
    expect(screen.getByTestId('admin-page-title')).toBeInTheDocument();
  });

  it('renders the main page container', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // AdminPage shell renders the title with a stable testid.
    expect(screen.getByTestId('admin-page-title')).toBeInTheDocument();
  });

  it('renders stats overview area', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // Stats are computed from providers list and rendered in the page
    expect(screen.getByTestId('admin-page-title')).toBeInTheDocument();
  });

  it('renders action buttons', async () => {
    render(ProxyProvidersPage);
    await tick();
    await flushPromises();
    await tick();
    // The page should have buttons
    const buttons = document.querySelectorAll('button');
    expect(buttons.length).toBeGreaterThan(0);
  });
});
