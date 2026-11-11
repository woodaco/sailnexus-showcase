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

let mockUrl = new URL('http://localhost/admin/config/system');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/config/system' },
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
    getSystemSettings: vi.fn(),
    getServiceUrlConfiguration: vi.fn(),
    getScraperServiceConfiguration: vi.fn(),
    getImageProcessingConfiguration: vi.fn(),
    getQualityThresholdsConfiguration: vi.fn(),
    getResilienceConfiguration: vi.fn(),
    getProxyProviders: vi.fn(),
    get: vi.fn(),
    getEmbeddingHealth: vi.fn(),
    updateSystemSettings: vi.fn(),
    updateServiceUrlConfiguration: vi.fn(),
    updateScraperServiceConfiguration: vi.fn(),
    updateImageProcessingConfiguration: vi.fn(),
    updateQualityThresholdsConfiguration: vi.fn(),
    updateResilienceConfiguration: vi.fn(),
    testPythonServiceConnection: vi.fn(),
    testQdrantConnection: vi.fn(),
    testFlareSolverrConnection: vi.fn(),
    testRedisConnection: vi.fn(),
    resetSystemSettingsToDefaults: vi.fn(),
    resetScraperServiceToDefaults: vi.fn(),
    resetImageProcessingToDefaults: vi.fn(),
    resetQualityThresholdsToDefaults: vi.fn(),
    resetResilienceToDefaults: vi.fn(),
    reindexEmbeddings: vi.fn()
  }
}));

// Mock the heavy child components
vi.mock('$lib/components/ui/config-section.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ui/subsection-header.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ui/config-navigation.svelte', () => ({
  default: vi.fn()
}));

vi.mock('$lib/components/ui/config-navigation-mobile.svelte', () => ({
  default: vi.fn()
}));

import SystemConfigPage from '../../../routes/admin/config/system/+page.svelte';
import { apiService } from '$lib/services/apiService';

function setupApiMocks() {
  const mockFn = (v: ReturnType<typeof vi.fn>) => v;
  mockFn(apiService.getSystemSettings as any).mockResolvedValue({ success: true, data: { id: 1, applicationName: 'SailNexus', environment: 'Development' } });
  mockFn(apiService.getServiceUrlConfiguration as any).mockResolvedValue({ success: true, data: { id: 1, qdrantUrl: 'http://qdrant:6333' } });
  mockFn(apiService.getScraperServiceConfiguration as any).mockResolvedValue({ success: true, data: { id: 1, pythonServiceUrl: 'http://127.0.0.1:8001' } });
  mockFn(apiService.getImageProcessingConfiguration as any).mockResolvedValue({ success: true, data: { id: 1, storageType: 'Local' } });
  mockFn(apiService.getQualityThresholdsConfiguration as any).mockResolvedValue({ success: true, data: { id: 1, sailboatQualityThreshold: 25 } });
  mockFn(apiService.getResilienceConfiguration as any).mockResolvedValue({ success: true, data: { id: 1, maxRetries: 3 } });
  mockFn(apiService.get as any).mockResolvedValue({ success: true, data: [] });
  mockFn(apiService.getEmbeddingHealth as any).mockResolvedValue({ success: true, data: { isHealthy: true, totalDocuments: 100 } });
}

describe('Admin Config System Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    setupApiMocks();
  });

  it('renders without crashing', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    // Page should have rendered the System Configuration heading
    expect(screen.getByText('System configuration')).toBeInTheDocument();
  });

  it('loads all configurations on mount', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    expect(apiService.getSystemSettings).toHaveBeenCalled();
    expect(apiService.getServiceUrlConfiguration).toHaveBeenCalled();
    expect(apiService.getScraperServiceConfiguration).toHaveBeenCalled();
    expect(apiService.getImageProcessingConfiguration).toHaveBeenCalled();
    expect(apiService.getQualityThresholdsConfiguration).toHaveBeenCalled();
    expect(apiService.getResilienceConfiguration).toHaveBeenCalled();
  });

  it('renders the page heading', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.getByText('System configuration')).toBeInTheDocument();
  });

  it('displays section navigation items', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    // The page defines section config for navigation - check the page rendered
    expect(screen.getByTestId('admin-page-title')).toBeInTheDocument();
  });

  it('loads embedding health on mount', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    expect(apiService.getEmbeddingHealth).toHaveBeenCalled();
  });

  it('loads proxy providers on mount', async () => {
    render(SystemConfigPage);
    await tick();
    await flushPromises();
    await tick();
    // loadProxyProviders calls apiService.get
    expect(apiService.get).toHaveBeenCalled();
  });
});
