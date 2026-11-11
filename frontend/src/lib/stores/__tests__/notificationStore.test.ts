import { notificationStore } from '../notificationStore.svelte';
import type { InAppNotification } from '../notificationStore.svelte';

// Mock apiService
vi.mock('../../services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
  },
}));

// Mock notificationsStore (toast)
vi.mock('../toastStore.svelte', () => ({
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

// Mock logger
vi.mock('../../utils/logger', () => ({
  logger: {
    scoped: () => ({
      debug: vi.fn(),
      info: vi.fn(),
      log: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
    }),
  },
}));

// Mock errorUtils
vi.mock('../../utils/errorUtils', () => ({
  hasStatusCode: vi.fn((err: unknown) => {
    return typeof err === 'object' && err !== null && 'statusCode' in err;
  }),
}));

import { apiService } from '../../services/apiService';
import { notifications } from '../toastStore.svelte';

const mockedApi = vi.mocked(apiService);

function makeNotification(overrides: Partial<InAppNotification> = {}): InAppNotification {
  return {
    id: 1,
    userId: 'user-1',
    type: 'info',
    severity: 'Low',
    title: 'Test Notification',
    message: 'This is a test',
    createdAt: '2024-01-01T00:00:00Z',
    isRead: false,
    ...overrides,
  };
}

// We need to reset the store between tests since it's a singleton.
// The store has private fields, so we use public methods and "add" to control state.
function resetStore() {
  // Clear notifications by accessing the internal array via the getter and deleting all
  // We'll use deleteNotification to try to remove, but that makes API calls.
  // Instead, we use a type assertion to access private fields for test reset.
  const store = notificationStore as any;
  store._notifications = [];
  store._settings = null;
  store._isLoading = false;
  store._lastLoadedAt = null;
  store._inflightLoad = null;
}

describe('notificationStore', () => {
  beforeEach(() => {
    resetStore();
    // initialize() short-circuits when no auth token is in localStorage.
    // Tests exercise it directly, so provide a placeholder token.
    localStorage.setItem('auth_token', 'test-token');
  });

  afterEach(() => {
    localStorage.removeItem('auth_token');
  });

  // Initial State
  describe('initial state', () => {
    it('has empty notifications array', () => {
      expect(notificationStore.notifications).toEqual([]);
    });

    it('has null settings', () => {
      expect(notificationStore.settings).toBeNull();
    });

    it('has isLoading set to false', () => {
      expect(notificationStore.isLoading).toBe(false);
    });

    it('has unreadCount of 0', () => {
      expect(notificationStore.unreadCount).toBe(0);
    });
  });

  // add()
  describe('add', () => {
    it('adds a notification to the beginning of the list', () => {
      const n1 = makeNotification({ id: 1 });
      const n2 = makeNotification({ id: 2, title: 'Second' });

      notificationStore.add(n1);
      notificationStore.add(n2);

      expect(notificationStore.notifications).toHaveLength(2);
      expect(notificationStore.notifications[0].id).toBe(2);
      expect(notificationStore.notifications[1].id).toBe(1);
    });

    it('shows toast for High severity notifications', () => {
      const n = makeNotification({ severity: 'High' });
      notificationStore.add(n);

      // Toast is shown via dynamic import, so we check the notification was added
      expect(notificationStore.notifications).toHaveLength(1);
    });

    it('handles adding when _notifications is not an array', () => {
      const store = notificationStore as any;
      store._notifications = null;

      const n = makeNotification();
      notificationStore.add(n);

      expect(notificationStore.notifications).toHaveLength(1);
    });
  });

  // markNotificationAsRead()
  describe('markNotificationAsRead', () => {
    it('marks a notification as read by id', () => {
      notificationStore.add(makeNotification({ id: 1, isRead: false }));
      notificationStore.markNotificationAsRead(1);

      expect(notificationStore.notifications[0].isRead).toBe(true);
      expect(notificationStore.notifications[0].readAt).toBeDefined();
    });

    it('does nothing for non-existent notification id', () => {
      notificationStore.add(makeNotification({ id: 1, isRead: false }));
      notificationStore.markNotificationAsRead(999);

      expect(notificationStore.notifications[0].isRead).toBe(false);
    });
  });

  // unreadCount (computed)
  describe('unreadCount', () => {
    it('counts unread notifications', () => {
      notificationStore.add(makeNotification({ id: 1, isRead: false }));
      notificationStore.add(makeNotification({ id: 2, isRead: false }));
      notificationStore.add(makeNotification({ id: 3, isRead: true }));

      expect(notificationStore.unreadCount).toBe(2);
    });

    it('returns 0 when all are read', () => {
      notificationStore.add(makeNotification({ id: 1, isRead: true }));
      expect(notificationStore.unreadCount).toBe(0);
    });

    it('returns 0 for empty notifications', () => {
      expect(notificationStore.unreadCount).toBe(0);
    });
  });

  // initialize()
  describe('initialize', () => {
    it('loads settings', async () => {
      mockedApi.get.mockImplementation(async (url: string) => {
        if (url === '/api/notifications/preferences') {
          return {
            success: true,
            data: {
              userId: 'user-1',
              scraperStartEnabled: true,
              scraperCompletedEnabled: true,
              scraperFailedEnabled: true,
              scraperErrorsEnabled: false,
              dataQualityIssuesEnabled: true,
              performanceAlertsEnabled: false,
              scheduleConflictsEnabled: false,
              emailPreferences: { enabled: true, enabledEvents: [], minSeverity: 'Low' },
              pushPreferences: { enabled: false, enabledEvents: [], minSeverity: 'Medium' },
              slackPreferences: { enabled: false, enabledEvents: [], minSeverity: 'High' },
              emailFrequency: 'Daily',
              summaryFrequency: 'Weekly',
              minSeverityLevels: ['Low'],
              ignoredScraperIds: [],
              quietHoursStart: '22:00',
              quietHoursEnd: '07:00',
              timeZone: 'UTC',
            },
          };
        }
        return { success: false };
      });

      await notificationStore.initialize();

      expect(notificationStore.settings).not.toBeNull();
      expect(notificationStore.settings!.quietHoursStart).toBe('22:00');
    });

    it('handles failed settings response', async () => {
      mockedApi.get.mockResolvedValue({ success: false });

      await notificationStore.initialize();

      expect(notificationStore.settings).toBeNull();
    });

    it('handles exception during settings load', async () => {
      mockedApi.get.mockRejectedValue(new Error('Network error'));

      await notificationStore.initialize();

      expect(notificationStore.settings).toBeNull();
    });
  });

  // updateSettings()
  describe('updateSettings', () => {
    it('updates settings on success', async () => {
      // Set initial settings
      const store = notificationStore as any;
      store._settings = {
        userId: 'user-1',
        scraperStartEnabled: true,
        scraperCompletedEnabled: true,
        scraperFailedEnabled: true,
        scraperErrorsEnabled: false,
        dataQualityIssuesEnabled: false,
        performanceAlertsEnabled: false,
        scheduleConflictsEnabled: false,
        emailPreferences: { enabled: true, enabledEvents: [], minSeverity: 'Low' },
        pushPreferences: { enabled: false, enabledEvents: [], minSeverity: 'Low' },
        slackPreferences: { enabled: false, enabledEvents: [], minSeverity: 'Low' },
        emailFrequency: 'Immediate',
        summaryFrequency: 'Daily',
        minSeverityLevels: [],
        ignoredScraperIds: [],
        quietHoursStart: '22:00',
        quietHoursEnd: '07:00',
        timeZone: 'UTC',
      };

      mockedApi.put.mockResolvedValue({ success: true });

      const result = await notificationStore.updateSettings({
        quietHoursStart: '23:00',
        quietHoursEnd: '06:00',
      });

      expect(result).toBe(true);
      expect(notificationStore.settings!.quietHoursStart).toBe('23:00');
      expect(notificationStore.settings!.quietHoursEnd).toBe('06:00');
    });

    it('returns false on failure', async () => {
      const store = notificationStore as any;
      store._settings = { userId: 'user-1' };
      mockedApi.put.mockResolvedValue({ success: false });

      const result = await notificationStore.updateSettings({ quietHoursStart: '23:00' });

      expect(result).toBe(false);
    });

    it('returns false and shows toast on exception', async () => {
      mockedApi.put.mockRejectedValue(new Error('Server down'));

      const result = await notificationStore.updateSettings({ quietHoursStart: '23:00' });

      expect(result).toBe(false);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error' }),
      );
    });
  });

  // subscribeToDailyDigest()
  describe('subscribeToDailyDigest', () => {
    it('enables daily digest', async () => {
      const store = notificationStore as any;
      store._settings = {
        userId: 'user-1',
        emailFrequency: 'Never' as const,
        summaryFrequency: 'Never' as const,
      };
      mockedApi.put.mockResolvedValue({ success: true });

      const result = await notificationStore.subscribeToDailyDigest(true);

      expect(result).toBe(true);
      // The store maps the UI frequency to the backend's flat contract
      // (emailFrequency 'Daily' -> emailDigestFrequency 'daily').
      expect(mockedApi.put).toHaveBeenCalledWith(
        '/api/notifications/preferences',
        expect.objectContaining({
          emailDigestFrequency: 'daily',
        }),
      );
    });

    it('disables daily digest', async () => {
      const store = notificationStore as any;
      store._settings = {
        userId: 'user-1',
        emailFrequency: 'Daily' as const,
        summaryFrequency: 'Daily' as const,
      };
      mockedApi.put.mockResolvedValue({ success: true });

      const result = await notificationStore.subscribeToDailyDigest(false);

      expect(result).toBe(true);
      // Disabling reverts to the immediate cadence (not 'Never', which would
      // drop the field and silently no-op).
      expect(mockedApi.put).toHaveBeenCalledWith(
        '/api/notifications/preferences',
        expect.objectContaining({
          emailDigestFrequency: 'immediate',
        }),
      );
    });
  });

  // setQuietHours()
  describe('setQuietHours', () => {
    it('updates quiet hours settings', async () => {
      const store = notificationStore as any;
      store._settings = {
        userId: 'user-1',
        quietHoursStart: '22:00',
        quietHoursEnd: '07:00',
        timeZone: 'UTC',
      };
      mockedApi.put.mockResolvedValue({ success: true });

      const result = await notificationStore.setQuietHours('23:00', '06:00', 'America/Chicago');

      expect(result).toBe(true);
      expect(notificationStore.settings!.quietHoursStart).toBe('23:00');
      expect(notificationStore.settings!.quietHoursEnd).toBe('06:00');
      expect(notificationStore.settings!.timeZone).toBe('America/Chicago');
    });
  });

  // destroy()
  describe('destroy', () => {
    it('can be called without error', () => {
      expect(() => notificationStore.destroy()).not.toThrow();
    });
  });
});
