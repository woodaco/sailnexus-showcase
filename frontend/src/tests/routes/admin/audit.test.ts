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

let mockUrl = new URL('http://localhost/admin/audit');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl, params: {},
        route: { id: '/admin/audit' },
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

vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    request: vi.fn()
  }
}));

vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({
  default: vi.fn()
}));
vi.mock('$lib/components/admin/LlmRequestLogsPanel.svelte', () => ({
  default: vi.fn()
}));

// Mock tabs
vi.mock('$lib/components/ui/tabs', () => ({
  Root: vi.fn(),
  List: vi.fn(),
  Trigger: vi.fn(),
  Content: vi.fn()
}));

import { apiService } from '$lib/services/apiService';
import AuditPage from '../../../routes/admin/audit/+page.svelte';

describe('Audit Logs Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(apiService.get).mockImplementation((url: string) => {
      if (url.includes('/statistics')) {
        return Promise.resolve({
          success: true,
          data: {
            totalActions: 250,
            uniqueUsers: 5,
            topActions: [{ action: 'Login', count: 100 }],
            dailyActivity: [{ date: '2026-02-22', count: 30 }]
          }
        });
      }
      if (url.includes('/audit')) {
        return Promise.resolve({
          success: true,
          data: {
            items: [
              {
                id: '1',
                action: 'LoginSuccessful',
                userEmail: 'admin@sailnexus.com',
                userId: 'admin-1',
                entityType: 'User',
                entityId: 'admin-1',
                details: 'User logged in successfully',
                ipAddress: '127.0.0.1',
                timestamp: new Date().toISOString()
              }
            ],
            page: 1,
            limit: 50,
            totalCount: 1,
            totalPages: 1
          }
        });
      }
      return Promise.resolve({ success: true, data: {} });
    });
  });

  // Title, subtitle, and document <title> live on the parent layout
  // (+layout.svelte). The page itself renders the audit log content
  // (export button, filters, table) inside the layout's children slot.

  it('renders the export button', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Export/ })).toBeInTheDocument();
    });
  });

  it('renders the audit log section after loading', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Audit log')).toBeInTheDocument();
    });
  });

  it('renders the filters section after loading', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText('Filters')).toBeInTheDocument();
    });
  });

  it('does not show access denied for admin users', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    expect(screen.queryByText('Access Denied')).not.toBeInTheDocument();
  });

  it('renders an entries-per-page summary in the audit log section description', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    await waitFor(() => {
      expect(screen.getByText(/entries · page/)).toBeInTheDocument();
    });
  });

  it('loads both audit logs and statistics via API', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    // The component calls apiService.get twice: once for audit logs, once for statistics
    expect(apiService.get).toHaveBeenCalledTimes(2);
  });

  it('calls API for audit logs and statistics', async () => {
    render(AuditPage);
    await tick();
    await flushPromises();
    await tick();
    expect(apiService.get).toHaveBeenCalled();
  });
});
