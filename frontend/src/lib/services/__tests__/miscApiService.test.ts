vi.mock('$lib/config', () => ({
  config: { apiUrl: 'https://api.example.com' },
}));

vi.mock('$lib/constants/localStorage', () => ({
  LocalStorageKeys: { AuthToken: 'auth_token' },
}));

vi.mock('$lib/stores/authStore.svelte', () => {
  // token is a read-only getter on the real store; back the mock with a
  // closure variable so tests can drive it via authStore.token = ...
  let _token: string | null = null;
  return {
    authStore: {
      get token() { return _token; },
      set token(v: string | null) { _token = v; },
    },
  };
});

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getCsrfHeaders: vi.fn(async () => ({ 'X-CSRF-TOKEN': 'csrf-1' })),
  },
}));

import {
  getVapidPublicKey,
  exportUserData,
  openManagedInstanceLogStream,
  resetStuckScheduledJobs,
} from '../miscApiService';
import { authStore } from '$lib/stores/authStore.svelte';

// authStore.token is a read-only getter in production; the mock above backs it
// with a writable setter, so drive it through a writable-typed handle.
const mockAuth = authStore as unknown as { token: string | null };

describe('getVapidPublicKey', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('GETs /api/notifications/vapid-key and returns the parsed JSON', async () => {
    fetchMock.mockResolvedValue({ ok: true, json: async () => ({ publicKey: 'vapid-abc' }) });
    const result = await getVapidPublicKey();
    expect(fetchMock).toHaveBeenCalledWith('/api/notifications/vapid-key');
    expect(result).toEqual({ publicKey: 'vapid-abc' });
  });

  it('throws including status + statusText on non-OK', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 500, statusText: 'Internal Error' });
    await expect(getVapidPublicKey()).rejects.toThrow(/500.*Internal Error/);
  });
});

describe('exportUserData', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    mockAuth.token = null;
  });
  afterEach(() => vi.unstubAllGlobals());

  it('returns the Blob body on success', async () => {
    const blob = new Blob(['data']);
    fetchMock.mockResolvedValue({ ok: true, blob: async () => blob });
    await expect(exportUserData()).resolves.toBe(blob);
  });

  it('attaches Authorization header when token is present', async () => {
    mockAuth.token = 'tk-1';
    fetchMock.mockResolvedValue({ ok: true, blob: async () => new Blob() });
    await exportUserData();
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/auth/export-data',
      expect.objectContaining({ headers: { Authorization: 'Bearer tk-1' } }),
    );
  });

  it('omits the headers entirely when no token is present', async () => {
    fetchMock.mockResolvedValue({ ok: true, blob: async () => new Blob() });
    await exportUserData();
    const init = fetchMock.mock.calls[0][1] as RequestInit;
    expect(init.headers).toBeUndefined();
  });

  it('throws "Export failed" on non-OK', async () => {
    fetchMock.mockResolvedValue({ ok: false });
    await expect(exportUserData()).rejects.toThrow('Export failed');
  });
});

describe('openManagedInstanceLogStream', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    localStorage.clear();
  });
  afterEach(() => vi.unstubAllGlobals());

  it('GETs the /logs endpoint with the supplied AbortSignal', async () => {
    const stub = { body: null } as unknown as Response;
    fetchMock.mockResolvedValue(stub);
    const ac = new AbortController();

    const result = await openManagedInstanceLogStream(33, ac.signal);

    expect(fetchMock).toHaveBeenCalledWith(
      'https://api.example.com/api/llm/managed-instances/33/logs',
      expect.objectContaining({ signal: ac.signal }),
    );
    expect(result).toBe(stub);
  });

  it('attaches Authorization from localStorage when a token is present', async () => {
    localStorage.setItem('auth_token', 'tk-fromstorage');
    fetchMock.mockResolvedValue({} as Response);

    await openManagedInstanceLogStream(1, new AbortController().signal);

    expect(fetchMock).toHaveBeenCalledWith(
      expect.any(String),
      expect.objectContaining({ headers: { Authorization: 'Bearer tk-fromstorage' } }),
    );
  });
});

describe('resetStuckScheduledJobs', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('POSTs to /api/admin/schedule/jobs/reset-stuck with cookie auth + CSRF + JSON Content-Type', async () => {
    fetchMock.mockResolvedValue({
      json: async () => ({ success: true, data: { resetCount: 3, message: 'Reset 3 stuck jobs' } }),
    });

    const result = await resetStuckScheduledJobs();

    expect(fetchMock).toHaveBeenCalledWith(
      '/api/admin/schedule/jobs/reset-stuck',
      expect.objectContaining({
        method: 'POST',
        credentials: 'include',
        headers: expect.objectContaining({
          'Content-Type': 'application/json',
          'X-CSRF-TOKEN': 'csrf-1',
        }),
      }),
    );
    expect(result).toEqual({ resetCount: 3, message: 'Reset 3 stuck jobs' });
  });

  it('unwraps the envelope data payload (returns undefined when an error envelope carries no data)', async () => {
    fetchMock.mockResolvedValue({
      json: async () => ({ success: false, error: { code: 'FORBIDDEN', message: 'forbidden' } }),
    });
    await expect(resetStuckScheduledJobs()).resolves.toBeUndefined();
  });
});
