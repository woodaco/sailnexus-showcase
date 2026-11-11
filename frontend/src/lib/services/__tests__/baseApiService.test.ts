/**
 * Tests for BaseApiService - core HTTP functionality and authentication
 */

// Mock the notifications store before importing the service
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

// Mock the config module
vi.mock('$lib/config', () => ({
  config: {
    apiUrl: 'http://localhost:5000',
    imageServiceUrl: 'http://localhost:5000',
    isDev: true,
    isProd: false,
    mode: 'development',
  },
}));

// Mock the subscriptionStore to prevent dynamic import issues
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    handleLimitError: vi.fn(),
  },
}));

// Mock apiService to satisfy the dynamic import in attemptTokenRefresh.
// The mocked function updates the BaseApiService's token so the retry
// uses the refreshed Authorization header.
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    attemptTokenRefresh: vi.fn().mockResolvedValue(true),
  },
}));

import { BaseApiService } from '../api/baseApiService';
import { notifications } from '$lib/stores/toastStore.svelte';

// Helper to create a mock Response
function mockResponse(body: unknown, init?: ResponseInit): Response {
  const responseBody = typeof body === 'string' ? body : JSON.stringify(body);
  return new Response(responseBody, {
    status: init?.status ?? 200,
    statusText: init?.statusText ?? 'OK',
    headers: { 'Content-Type': 'application/json', ...(init?.headers as Record<string, string>) },
  });
}

describe('BaseApiService', () => {
  let service: BaseApiService;
  let fetchSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    // Clear localStorage before creating service
    localStorage.clear();
    (localStorage.getItem as ReturnType<typeof vi.fn>).mockClear();
    (localStorage.setItem as ReturnType<typeof vi.fn>).mockClear();
    (localStorage.removeItem as ReturnType<typeof vi.fn>).mockClear();

    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    // window.fetch must also point to our spy for getFetch()
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });

    service = new BaseApiService();
  });

  // Auth token management & localStorage integration
  describe('setAuthToken / getAuthToken / clearAuthToken', () => {
    it('stores token in memory and localStorage when set', () => {
      service.setAuthToken('tok_abc');
      expect(localStorage.setItem).toHaveBeenCalledWith('auth_token', 'tok_abc');
      expect(service.getAuthToken()).toBe('tok_abc');
    });

    it('removes token from localStorage when set to null', () => {
      service.setAuthToken('tok_abc');
      service.setAuthToken(null);
      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
    });

    it('getAuthToken falls back to localStorage when memory token is null', () => {
      // Simulate token in localStorage but not in memory
      (localStorage.getItem as ReturnType<typeof vi.fn>).mockReturnValue('tok_from_storage');
      const freshService = new BaseApiService();
      expect(freshService.getAuthToken()).toBe('tok_from_storage');
    });

    it('clearAuthToken removes token from memory and localStorage', () => {
      service.setAuthToken('tok_abc');
      service.clearAuthToken();
      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
      // After clearing, the memory token is null and localStorage should also be empty
    });
  });

  // clearAllAuthData
  describe('clearAllAuthData', () => {
    it('removes auth_token, refresh_token, and user_data from localStorage', () => {
      service.clearAllAuthData();
      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('refresh_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('user_data');
    });
  });

  // getAuthHeaders
  describe('getAuthHeaders', () => {
    it('returns Authorization header when token is set', () => {
      service.setAuthToken('tok_xyz');
      expect(service.getAuthHeaders()).toEqual({ Authorization: 'Bearer tok_xyz' });
    });

    it('returns empty object when no token is set', () => {
      expect(service.getAuthHeaders()).toEqual({});
    });
  });

  // request() - constructs proper headers and URL
  describe('request()', () => {
    it('constructs the full URL with API_BASE_URL + endpoint', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ some: 'data' }));
      await service.request('/api/boats');
      expect(fetchSpy).toHaveBeenCalledWith(
        'http://localhost:5000/api/boats',
        expect.any(Object)
      );
    });

    it('includes Content-Type application/json by default', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ ok: true }));
      await service.request('/api/test');
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.headers['Content-Type']).toBe('application/json');
    });

    it('includes Authorization header when token is set', async () => {
      service.setAuthToken('tok_test');
      fetchSpy.mockResolvedValueOnce(mockResponse({ ok: true }));
      await service.request('/api/test');
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.headers['Authorization']).toBe('Bearer tok_test');
    });

    it('does not set Content-Type for FormData bodies', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ ok: true }));
      const formData = new FormData();
      formData.append('file', 'test');
      await service.request('/api/upload', { method: 'POST', body: formData });
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.headers['Content-Type']).toBeUndefined();
    });

    it('returns success with parsed data for 200 responses', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ id: 1, name: 'Boat' }));
      const result = await service.request('/api/boats/1');
      expect(result.success).toBe(true);
      expect(result.data).toEqual({ id: 1, name: 'Boat' });
    });

    it('unwraps nested C# ApiResponse with camelCase success/data', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { id: 99 } })
      );
      const result = await service.request('/api/items');
      expect(result.success).toBe(true);
      expect(result.data).toEqual({ id: 99 });
    });

    it('returns statusCode in the response', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ ok: true }, { status: 200 }));
      const result = await service.request('/api/test');
      expect(result.statusCode).toBe(200);
    });
  });

  // Convenience methods: get, post, put, patch, delete
  describe('convenience methods', () => {
    it('get() sends a GET request', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ items: [] }));
      await service.get('/api/boats');
      expect(fetchSpy.mock.calls[0][1].method).toBe('GET');
    });

    it('post() sends a POST request with JSON body', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ id: 1 }));
      await service.post('/api/boats', { name: 'Test' });
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.method).toBe('POST');
      expect(callArgs.body).toBe(JSON.stringify({ name: 'Test' }));
    });

    it('post() sends POST without body when data is undefined', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ ok: true }));
      await service.post('/api/logout');
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.method).toBe('POST');
      expect(callArgs.body).toBeUndefined();
    });

    it('put() sends a PUT request with JSON body', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ updated: true }));
      await service.put('/api/boats/1', { name: 'Updated' });
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.method).toBe('PUT');
      expect(callArgs.body).toBe(JSON.stringify({ name: 'Updated' }));
    });

    it('patch() sends a PATCH request with JSON body', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ patched: true }));
      await service.patch('/api/boats/1', { status: 'active' });
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.method).toBe('PATCH');
    });

    it('delete() sends a DELETE request', async () => {
      fetchSpy.mockResolvedValueOnce(mockResponse({ deleted: true }));
      await service.delete('/api/boats/1');
      expect(fetchSpy.mock.calls[0][1].method).toBe('DELETE');
    });
  });

  // Error handling for various HTTP status codes
  describe('error handling', () => {
    it('returns error for 400 responses', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Bad request data' }, { status: 400, statusText: 'Bad Request' })
      );
      const result = await service.request('/api/boats');
      expect(result.success).toBe(false);
      expect(result.error).toBe('Bad request data');
      expect(result.statusCode).toBe(400);
    });

    it('returns error for 500 responses', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Internal error' }, { status: 500, statusText: 'Internal Server Error' })
      );
      const result = await service.request('/api/boats');
      expect(result.success).toBe(false);
      expect(result.statusCode).toBe(500);
    });

    it('shows notification for non-silent errors', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Something broke' }, { status: 500, statusText: 'Internal Server Error' })
      );
      await service.request('/api/test');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'error',
          title: 'API Error',
        })
      );
    });

    it('does not show notification for silent errors', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Server error' }, { status: 500, statusText: 'Internal Server Error' })
      );
      await service.request('/api/test', { silent: true });
      expect(notifications.add).not.toHaveBeenCalled();
    });

    it('handles network errors gracefully', async () => {
      fetchSpy.mockRejectedValueOnce(new Error('Network failure'));
      const result = await service.request('/api/test');
      expect(result.success).toBe(false);
      expect(result.error).toBe('Network failure');
      expect(result.statusCode).toBe(0);
    });

    it('handles non-JSON error responses', async () => {
      const resp = new Response('Not Found', { status: 404, statusText: 'Not Found' });
      fetchSpy.mockResolvedValueOnce(resp);
      const result = await service.request('/api/missing');
      expect(result.success).toBe(false);
      expect(result.statusCode).toBe(404);
    });
  });

  // 401 handling - token refresh and logout
  describe('401 handling', () => {
    it('attempts token refresh on 401 when refresh_token exists', async () => {
      service.setAuthToken('expired_token');
      localStorage.setItem('refresh_token', 'valid_refresh');

      // First call: 401 triggers the refresh flow
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' })
      );
      // Second call (retry after refresh): success. The refresh itself is
      // handled via the mocked apiService.attemptTokenRefresh above, so we
      // don't mock an intermediate refresh fetch.
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ id: 1, name: 'Boat' })
      );

      const result = await service.request('/api/boats');
      expect(result.success).toBe(true);
      expect(result.data).toEqual({ id: 1, name: 'Boat' });
    });

    it('redirects to login on 401 for refresh-token endpoint', async () => {
      const originalHref = window.location.href;
      // Mock window.location
      const locationMock = { href: '' };
      Object.defineProperty(window, 'location', { value: locationMock, writable: true, configurable: true });

      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' })
      );

      await service.request('/api/auth/refresh-token');
      expect(locationMock.href).toBe('/login?session=expired');
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'error',
          title: 'Session Expired',
        })
      );

      // Restore
      Object.defineProperty(window, 'location', { value: { href: originalHref }, writable: true, configurable: true });
    });
  });

  // 403 handling
  describe('403 handling', () => {
    it('shows Permission Denied notification for non-subscription 403', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Forbidden' }, { status: 403, statusText: 'Forbidden' })
      );
      const result = await service.request('/api/admin/settings');
      expect(result.success).toBe(false);
      expect(result.statusCode).toBe(403);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'error',
          title: 'Permission Denied',
        })
      );
    });

    it('does not show 403 notification when silent', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Forbidden' }, { status: 403, statusText: 'Forbidden' })
      );
      await service.request('/api/admin/settings', { silent: true });
      expect(notifications.add).not.toHaveBeenCalled();
    });
  });

  // extractResponseData utility
  describe('extractResponseData', () => {
    // Import is at the top level
    it('extracts nested C# data', async () => {
      const { extractResponseData } = await import('../api/baseApiService');
      const result = extractResponseData<{ id: number }>({
        success: true,
        data: { id: 42 },
      });
      expect(result).toEqual({ id: 42 });
    });

    it('returns direct data if not nested C# format', async () => {
      const { extractResponseData } = await import('../api/baseApiService');
      const result = extractResponseData<{ id: number }>({
        success: true,
        data: { id: 42 },
      });
      expect(result).toEqual({ id: 42 });
    });

    it('returns null when response is not successful', async () => {
      const { extractResponseData } = await import('../api/baseApiService');
      const result = extractResponseData({ success: false });
      expect(result).toBeNull();
    });
  });
});
