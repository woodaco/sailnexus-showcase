/**
 * FIND-087 characterization — requests retried after a token refresh return
 * the raw backend envelope as `data`.
 *
 * Intended (BAR FIND-087 "One response parser"): the retry-after-refresh path
 * and the normal path share one unwrap function, so `get` resolves `data` to
 * the envelope's inner `data` on both paths.
 *
 * CURRENT (pinned): the 401 → refresh → retry branch in ApiService.request
 * returns `{ success: true, data: retryData }` where `retryData` is the whole
 * parsed body — `{ success, data, message }` — while the normal path unwraps it.
 * The fix slice flips the CURRENT assertion.
 */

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

vi.mock('$lib/config', () => ({
  config: {
    apiUrl: 'http://localhost:5000',
    imageServiceUrl: 'http://localhost:5000',
    isDev: true,
    isProd: false,
    mode: 'development',
  },
  API_BASE_URL: 'http://localhost:5000',
}));

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    handleLimitError: vi.fn(),
  },
}));

import type { Mock } from 'vitest';
import { apiService } from './apiService';

function mockResponse(body: unknown, status = 200, statusText = 'OK'): Response {
  return new Response(JSON.stringify(body), {
    status,
    statusText,
    headers: { 'Content-Type': 'application/json' },
  });
}

const envelope = { success: true, data: { id: 7, name: 'Boat' }, message: 'ok' };

describe('ApiService 401 → refresh → retry (FIND-087 characterization)', () => {
  let fetchSpy: ReturnType<typeof vi.fn>;
  let refreshHandler: Mock<() => Promise<boolean>>;

  beforeEach(() => {
    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });
    apiService.invalidateCachedGets();
    apiService.setAuthToken('expired_token');
    refreshHandler = vi.fn(async () => {
      apiService.setAuthToken('refreshed_token');
      return true;
    });
    apiService.registerTokenRefreshHandler(refreshHandler);
  });

  it('FIND-087_get_afterRefreshRetry_returnsUnwrappedData', async () => {
    fetchSpy
      .mockResolvedValueOnce(mockResponse({ message: 'Unauthorized' }, 401, 'Unauthorized'))
      .mockResolvedValueOnce(mockResponse(envelope));

    const result = await apiService.get<{ id: number; name: string }>('/api/w3/refresh-retry');

    expect(refreshHandler).toHaveBeenCalledTimes(1);
    expect(fetchSpy).toHaveBeenCalledTimes(2);
    const retryInit = fetchSpy.mock.calls[1][1] as RequestInit;
    expect((retryInit.headers as Record<string, string>)['Authorization']).toBe('Bearer refreshed_token');
    expect(result.success).toBe(true);
    // FIND-087: the unwrap path returns the inner data, not the raw envelope.
    expect(result.data).toEqual({ id: 7, name: 'Boat' });
  });

  it('CONTRAST_get_withoutRefresh_unwrapsEnvelope', async () => {
    fetchSpy.mockResolvedValueOnce(mockResponse(envelope));

    const result = await apiService.get<{ id: number; name: string }>('/api/w3/no-refresh');

    expect(refreshHandler).not.toHaveBeenCalled();
    expect(result.success).toBe(true);
    expect(result.data).toEqual({ id: 7, name: 'Boat' });
  });

  it('concurrent_401s_fireExactlyOneRefresh_andBothRetriesSucceed', async () => {
    // Two different endpoints so the GET dedupe cache doesn't collapse them
    // into a single request before the 401 handler is reached.
    let callCount = 0;
    fetchSpy.mockImplementation(() => {
      callCount++;
      if (callCount <= 2) {
        return Promise.resolve(mockResponse({ message: 'Unauthorized' }, 401, 'Unauthorized'));
      }
      return Promise.resolve(mockResponse(envelope));
    });

    const [resultA, resultB] = await Promise.all([
      apiService.get<{ id: number; name: string }>('/api/w3/concurrent-a'),
      apiService.get<{ id: number; name: string }>('/api/w3/concurrent-b'),
    ]);

    // Dedup invariant: exactly one refresh despite two concurrent 401s
    expect(refreshHandler).toHaveBeenCalledTimes(1);
    // No dropped retries — both requests succeed after refresh
    expect(resultA.success).toBe(true);
    expect(resultB.success).toBe(true);
    // 4 fetches total: 2 initial 401s + 2 retries
    expect(fetchSpy).toHaveBeenCalledTimes(4);
  });

  it('FIND-087_post_afterRefreshRetry_returnsUnwrappedData', async () => {
    const postEnvelope = { success: true, data: { id: 42, status: 'saved' }, message: 'ok' };
    // POST triggers ensureCsrfToken() which makes a GET to /api/auth/csrf-token first.
    fetchSpy
      .mockResolvedValueOnce(mockResponse({ success: true, data: { token: 'csrf123' } })) // CSRF fetch
      .mockResolvedValueOnce(mockResponse({ message: 'Unauthorized' }, 401, 'Unauthorized')) // POST 401
      .mockResolvedValueOnce(mockResponse(postEnvelope)); // POST retry

    const result = await apiService.post<{ id: number; status: string }>('/api/w3/refresh-retry-post', { name: 'test' });

    expect(refreshHandler).toHaveBeenCalledTimes(1);
    expect(fetchSpy).toHaveBeenCalledTimes(3);
    const retryInit = fetchSpy.mock.calls[2][1] as RequestInit;
    expect((retryInit.headers as Record<string, string>)['Authorization']).toBe('Bearer refreshed_token');
    expect(result.success).toBe(true);
    expect(result.data).toEqual({ id: 42, status: 'saved' });
  });

  it('FIND-087_getPaged_afterRefreshRetry_returnsUnwrappedData', async () => {
    const pagedEnvelope = {
      success: true,
      data: { items: [{ id: 1, name: 'Boat1' }], totalCount: 1, pageNumber: 1, pageSize: 10 },
      message: 'ok'
    };
    fetchSpy
      .mockResolvedValueOnce(mockResponse({ message: 'Unauthorized' }, 401, 'Unauthorized'))
      .mockResolvedValueOnce(mockResponse(pagedEnvelope));

    const result = await apiService.getPaged<{ id: number; name: string }>('/api/w3/refresh-retry-paged');

    expect(refreshHandler).toHaveBeenCalledTimes(1);
    expect(fetchSpy).toHaveBeenCalledTimes(2);
    const retryInit = fetchSpy.mock.calls[1][1] as RequestInit;
    expect((retryInit.headers as Record<string, string>)['Authorization']).toBe('Bearer refreshed_token');
    expect(result.items).toEqual([{ id: 1, name: 'Boat1' }]);
    expect(result.totalCount).toBe(1);
  });
});
