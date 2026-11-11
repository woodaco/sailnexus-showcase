/**
 * ApiService GET dedupe cache: repeat reads within the TTL share one
 * network call, and callers can opt out with the standard RequestInit
 * `cache: 'no-store'` for GETs that must be minted fresh every time.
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

import { apiService } from '../apiService';

function mockResponse(body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status: 200,
    statusText: 'OK',
    headers: { 'Content-Type': 'application/json' },
  });
}

describe('ApiService GET dedupe', () => {
  let fetchSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });
    (apiService as unknown as { csrfToken: string }).csrfToken = 'test-csrf-token';
    apiService.invalidateCachedGets();
  });

  it('serves a repeat GET from the cache within the TTL', async () => {
    fetchSpy.mockImplementation(async () => mockResponse({ success: true, data: { items: [] } }));
    await apiService.get('/api/boats');
    await apiService.get('/api/boats');
    expect(fetchSpy).toHaveBeenCalledTimes(1);
  });

  it('drops the deduped GETs after a write so the next read is fresh', async () => {
    // Favoriting on the listings page then opening the detail page within
    // the TTL must not re-serve the pre-write favorites list.
    fetchSpy.mockImplementation(async () => mockResponse({ success: true, data: { items: [] } }));
    await apiService.get('/api/favorites');
    await apiService.post('/api/favorites', { boatListingId: 1 });
    await apiService.get('/api/favorites');
    const gets = fetchSpy.mock.calls.filter(([, init]) => (init as RequestInit)?.method === 'GET');
    expect(gets).toHaveLength(2);
  });

  it("bypasses the cache when the caller passes cache: 'no-store'", async () => {
    // /api/mfa/setup mints a new TOTP secret per call; a cached promise
    // would replay the first secret (or hide a later server error).
    fetchSpy.mockImplementation(async () => mockResponse({ success: true, data: { secret: 'x' } }));
    await apiService.get('/api/mfa/setup', { cache: 'no-store' });
    await apiService.get('/api/mfa/setup', { cache: 'no-store' });
    expect(fetchSpy).toHaveBeenCalledTimes(2);
  });

  it('does not let a no-store call poison the cache for a normal one', async () => {
    fetchSpy.mockImplementation(async () => mockResponse({ success: true, data: {} }));
    await apiService.get('/api/mfa/setup', { cache: 'no-store' });
    await apiService.get('/api/mfa/setup');
    expect(fetchSpy).toHaveBeenCalledTimes(2);
  });
});
