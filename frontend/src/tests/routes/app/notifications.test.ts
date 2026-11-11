import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mock Svelte 5 component helper
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/notifications');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/notifications' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  subscription: { plan: 'pro', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    get token() { return 'mock-token'; }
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

// Mock notificationStore
const mockSettings = {
  scraperStartEnabled: false,
  scraperCompletedEnabled: true,
  scraperFailedEnabled: true,
  scraperErrorsEnabled: true,
  dataQualityIssuesEnabled: true,
  performanceAlertsEnabled: true,
  scheduleConflictsEnabled: false,
  emailPreferences: { enabled: true, enabledEvents: [], minSeverity: 'Medium' },
  pushPreferences: { enabled: false, enabledEvents: [], minSeverity: 'Medium' },
  emailFrequency: 'Daily',
  summaryFrequency: 'Daily',
  minSeverityLevels: [],
  ignoredScraperIds: [],
  quietHoursStart: '22:00',
  quietHoursEnd: '08:00',
  timeZone: 'UTC'
};

vi.mock('$lib/stores/notificationStore.svelte', () => ({
  notificationStore: {
    get settings() { return mockSettings; },
    initialize: vi.fn().mockResolvedValue(undefined),
    updateSettings: vi.fn().mockResolvedValue(true),
    testNotification: vi.fn().mockResolvedValue(true),
    // Inbox feed surface read by the default InboxTab (added a6aa2bf5).
    // Without these the tab dereferences undefined during render and every
    // page test waitFor-times-out.
    get notifications() { return []; },
    get unreadCount() { return 0; },
    get inboxTotal() { return 0; },
    get inboxHasMore() { return false; },
    get inboxLoadingMore() { return false; },
    markRead: vi.fn().mockResolvedValue(undefined),
    markAllRead: vi.fn().mockResolvedValue(undefined),
    loadMoreInbox: vi.fn().mockResolvedValue(undefined)
  }
}));

const mockPriceAlerts = [
  { id: 1, name: 'Beneteau 40', kindLabel: 'Price Reduction', matchCount: 0, pausedUntil: null, boatTitle: 'Beneteau 40', make: 'Beneteau', model: '40', targetPrice: 200000, alertType: 'PriceReduction', isActive: true, notificationMethod: 'Email' },
  { id: 2, name: 'Catalina 355', kindLabel: 'New Listing', matchCount: 0, pausedUntil: null, boatTitle: 'Catalina 355', make: 'Catalina', model: '355', targetPrice: 150000, alertType: 'NewListing', isActive: false, notificationMethod: 'Push' }
];

const mockDevices = [
  { id: 1, deviceName: 'Chrome Browser', deviceType: 'Web', isActive: true, appVersion: '1.0.0', lastUsed: '2026-02-20T10:00:00Z' },
  { id: 2, deviceName: 'iPhone 15', deviceType: 'iOS', isActive: true, appVersion: '2.0.0', lastUsed: '2026-02-19T08:00:00Z' }
];

vi.mock('$lib/stores/notificationManagementStore.svelte', () => ({
  notificationManagementStore: {
    get priceAlerts() { return mockPriceAlerts; },
    get activePriceAlerts() { return mockPriceAlerts.filter(a => a.isActive); },
    get devices() { return mockDevices; },
    get activeDevices() { return mockDevices.filter(d => d.isActive); },
    get loading() { return { priceAlerts: false, devices: false }; },
    loadAll: vi.fn().mockResolvedValue(undefined),
    registerDevice: vi.fn().mockResolvedValue(undefined),
    removeDevice: vi.fn().mockResolvedValue(undefined)
  }
}));

vi.mock('$lib/services/apiService', () => {
  const mockApiService = {
    get: vi.fn().mockResolvedValue({ success: true, data: {} }),
    post: vi.fn().mockResolvedValue({ success: true, data: {} })
  };
  return {
    default: mockApiService,
    apiService: mockApiService
  };
});

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

// Helpers

async function renderNotifications() {
  const Page = (await import('../../../routes/app/notifications/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// The page defaults to the Inbox tab (a6aa2bf5); Overview-tab assertions must
// activate it first by clicking its tab trigger and letting the bound
// activeTab swap the rendered panel.
async function switchToOverviewTab() {
  await fireEvent.click(screen.getByTestId('notifications-tab-overview'));
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
}

// Tests

describe('Notifications Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/notifications');
  });

  describe('rendering', () => {
    it('renders the notifications page container', { timeout: 30000 }, async () => {
      await renderNotifications();
      expect(screen.getByTestId('notifications-page')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderNotifications();
      await waitFor(() => {
        expect(document.title).toBe('Notification Center — SailNexus');
      });
    });

    it('displays the Notification Center heading', async () => {
      await renderNotifications();
      expect(screen.getByText('Notification Center')).toBeInTheDocument();
    });

    it('displays the page description', async () => {
      await renderNotifications();
      expect(screen.getByText('Comprehensive notification and alert management')).toBeInTheDocument();
    });
  });

  describe('quick stats header', () => {
    it('displays the active alerts count', async () => {
      await renderNotifications();
      const statEl = screen.getByTestId('notifications-stat-active');
      expect(statEl).toBeInTheDocument();
      expect(statEl.textContent).toContain('1'); // 1 active alert
    });
  });

  describe('tab navigation', () => {
    it('renders the Overview tab', async () => {
      await renderNotifications();
      expect(screen.getByTestId('notifications-tab-overview')).toBeInTheDocument();
    });

    it('renders the Alerts tab', async () => {
      await renderNotifications();
      expect(screen.getByTestId('notifications-tab-alerts')).toBeInTheDocument();
    });

    it('renders the Devices tab', async () => {
      await renderNotifications();
      expect(screen.getByTestId('notifications-tab-devices')).toBeInTheDocument();
    });

    it('renders the Preferences tab', async () => {
      await renderNotifications();
      expect(screen.getByTestId('notifications-tab-preferences')).toBeInTheDocument();
    });
  });

  describe('overview tab content', () => {
    it('renders the Quick Actions card', async () => {
      await renderNotifications();
      await switchToOverviewTab();
      expect(screen.getByTestId('notifications-quick-actions')).toBeInTheDocument();
    });

    it('displays the Manage Price Alerts button', async () => {
      await renderNotifications();
      await switchToOverviewTab();
      expect(screen.getByText('Manage Price Alerts')).toBeInTheDocument();
    });

    it('displays notification service statuses', async () => {
      await renderNotifications();
      await switchToOverviewTab();
      expect(screen.getByText('Email Service')).toBeInTheDocument();
      expect(screen.getByText('Push Service')).toBeInTheDocument();
    });

    it('displays recent price alerts when available', async () => {
      await renderNotifications();
      await switchToOverviewTab();
      expect(screen.getByText('Beneteau 40')).toBeInTheDocument();
    });
  });

  describe('data loading', () => {
    it('calls notificationStore.initialize on mount', async () => {
      const { notificationStore } = await import('$lib/stores/notificationStore.svelte');
      await renderNotifications();
      expect(notificationStore.initialize).toHaveBeenCalled();
    });

    it('calls notificationManagementStore.loadAll on mount', async () => {
      const { notificationManagementStore } = await import('$lib/stores/notificationManagementStore.svelte');
      await renderNotifications();
      expect(notificationManagementStore.loadAll).toHaveBeenCalled();
    });
  });

  describe('interactions', () => {
    it('navigates to /app/alerts when Manage Price Alerts is clicked', async () => {
      const { goto } = await import('$app/navigation');
      await renderNotifications();
      await switchToOverviewTab();
      const btn = screen.getByText('Manage Price Alerts');
      await fireEvent.click(btn);
      await tick();
      expect(goto).toHaveBeenCalledWith('/app/alerts');
    });
  });
});
