import { probeAutonomyHealth, fetchAutonomyCosts, AUTONOMY_URL } from '../autonomyService';

describe('AUTONOMY_URL constant', () => {
  it('points at the documented locally-bound port (127.0.0.1:9191)', () => {
    expect(AUTONOMY_URL).toBe('http://127.0.0.1:9191');
  });
});

describe('probeAutonomyHealth', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('returns true when fetch resolves (any response counts under no-cors)', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 404 });
    await expect(probeAutonomyHealth()).resolves.toBe(true);
  });

  it('uses no-cors mode (the autonomy probe is opaque)', async () => {
    fetchMock.mockResolvedValue({ ok: true });
    await probeAutonomyHealth();
    expect(fetchMock).toHaveBeenCalledWith(
      'http://127.0.0.1:9191/healthz',
      expect.objectContaining({ mode: 'no-cors' }),
    );
  });

  it('returns false when fetch rejects (network/DNS/timeout)', async () => {
    fetchMock.mockRejectedValue(new Error('ECONNREFUSED'));
    await expect(probeAutonomyHealth()).resolves.toBe(false);
  });

  it('returns false on AbortSignal.timeout firing', async () => {
    fetchMock.mockRejectedValue(new DOMException('aborted', 'TimeoutError'));
    await expect(probeAutonomyHealth(50)).resolves.toBe(false);
  });
});

describe('fetchAutonomyCosts', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('GETs /api/costs and returns the parsed JSON body on success', async () => {
    const body = { total: 12.34, by_model: { 'opus-4-7': 10 } };
    fetchMock.mockResolvedValue({ ok: true, json: async () => body });

    const result = await fetchAutonomyCosts();

    expect(fetchMock).toHaveBeenCalledWith(
      'http://127.0.0.1:9191/api/costs',
      expect.objectContaining({ headers: { Accept: 'application/json' } }),
    );
    expect(result).toEqual(body);
  });

  it('throws "HTTP <status>" on non-OK', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 503 });
    await expect(fetchAutonomyCosts()).rejects.toThrow('HTTP 503');
  });

  it('propagates fetch failure (network error, timeout)', async () => {
    fetchMock.mockRejectedValue(new Error('connection reset'));
    await expect(fetchAutonomyCosts()).rejects.toThrow('connection reset');
  });
});
