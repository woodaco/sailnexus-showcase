import { vi, describe, it, expect, beforeAll } from 'vitest';

/**
 * Regression test for the Web Push backend contract (FIND-079).
 *
 * pushService talks to the PushSubscriptionController, which is mounted at
 * `api/push/*`. Because the frontend issues same-origin relative requests
 * (API_BASE_URL is '' and the Vite dev proxy / prod reverse proxy strip
 * nothing), the endpoint string passed to apiService MUST carry the full
 * `/api/push/...` path — not a bare `/push/...`. The latter misses every
 * route and 404s, so every push action silently fails.
 *
 * These tests pin the exact endpoint each action hits against the backend
 * route table in Controllers/Notifications/PushSubscriptionController.cs:
 *   GET    /api/push/public-key
 *   POST   /api/push/subscribe
 *   DELETE /api/push/unsubscribe
 *   POST   /api/push/test
 */

// pushService imports apiService as its DEFAULT export.
vi.mock('../apiService', () => ({
  default: {
    get: vi.fn(),
    post: vi.fn(),
    delete: vi.fn()
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }),
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn()
  }
}));

import apiService from '../apiService';
import { pushService } from '../pushService.svelte';

const mockGet = apiService.get as ReturnType<typeof vi.fn>;
const mockPost = apiService.post as ReturnType<typeof vi.fn>;
const mockDelete = apiService.delete as ReturnType<typeof vi.fn>;

// Browser Web Push APIs happy-dom does not provide. isSupported() requires all
// three to exist for any of the actions under test to run (vs short-circuit
// with "unsupported"). Reconfigured per test via the vi.fn members below
// (vitest mockReset clears implementations between tests).
const swMock = {
  getRegistration: vi.fn(),
  register: vi.fn(),
  ready: Promise.resolve()
};
const notificationMock = {
  permission: 'granted' as NotificationPermission,
  requestPermission: vi.fn()
};
class PushManagerStub {}

beforeAll(() => {
  (navigator as any).serviceWorker = swMock;
  (globalThis as any).Notification = notificationMock;
  (globalThis as any).PushManager = PushManagerStub;
});

describe('pushService backend endpoints (FIND-079)', () => {
  it('getStatus GETs /api/push/public-key', async () => {
    mockGet.mockResolvedValue({ data: { enabled: true, publicKey: 'Bpub' } });
    swMock.getRegistration.mockResolvedValue({
      pushManager: { getSubscription: async () => ({ endpoint: 'https://push.example/ep' }) }
    });

    const status = await pushService.getStatus();

    expect(mockGet).toHaveBeenCalledTimes(1);
    expect(mockGet).toHaveBeenCalledWith('/api/push/public-key');
    expect(status.enabledOnServer).toBe(true);
    expect(status.subscribed).toBe(true);
  });

  it('subscribe reads /api/push/public-key then POSTs /api/push/subscribe', async () => {
    mockGet.mockResolvedValue({ data: { enabled: true, publicKey: 'Bpub' } });
    const fakeSub = {
      endpoint: 'https://push.example/ep',
      toJSON: () => ({ endpoint: 'https://push.example/ep', keys: { p256dh: 'p256', auth: 'auth' } })
    };
    // Force registerSW() down the register() branch (no pre-existing reg).
    swMock.getRegistration.mockResolvedValue(null);
    swMock.register.mockResolvedValue({
      pushManager: {
        getSubscription: async () => null,
        subscribe: async () => fakeSub
      }
    });
    mockPost.mockResolvedValue({
      data: { id: 1, endpoint: fakeSub.endpoint, createdAt: '', lastSeenAt: '', isActive: true }
    });

    const result = await pushService.subscribe();

    expect(mockGet).toHaveBeenCalledWith('/api/push/public-key');
    expect(mockPost).toHaveBeenCalledTimes(1);
    expect(mockPost).toHaveBeenCalledWith(
      '/api/push/subscribe',
      expect.objectContaining({ endpoint: fakeSub.endpoint })
    );
    expect(result.endpoint).toBe(fakeSub.endpoint);
  });

  it('unsubscribe DELETEs /api/push/unsubscribe with the endpoint JSON body', async () => {
    const fakeSub = {
      endpoint: 'https://push.example/ep',
      unsubscribe: vi.fn()
    };
    swMock.getRegistration.mockResolvedValue({
      pushManager: { getSubscription: async () => fakeSub }
    });
    mockDelete.mockResolvedValue({ data: { disabled: 1 } });

    await pushService.unsubscribe();

    expect(mockDelete).toHaveBeenCalledTimes(1);
    expect(mockDelete).toHaveBeenCalledWith('/api/push/unsubscribe', {
      body: JSON.stringify({ endpoint: fakeSub.endpoint }),
      headers: { 'Content-Type': 'application/json' }
    });
    // Browser-side teardown still runs after the backend call.
    expect(fakeSub.unsubscribe).toHaveBeenCalledTimes(1);
  });

  it('sendTest POSTs /api/push/test', async () => {
    mockPost.mockResolvedValue({ data: { delivered: true } });

    const data = await pushService.sendTest();

    expect(mockPost).toHaveBeenCalledTimes(1);
    expect(mockPost).toHaveBeenCalledWith('/api/push/test', {});
    expect(data).toEqual({ delivered: true });
  });
});
