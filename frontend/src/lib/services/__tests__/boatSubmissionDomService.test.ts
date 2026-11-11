vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    getAuthHeaders: vi.fn(() => ({ Authorization: 'Bearer test-token' })),
  },
}));

vi.mock('$lib/config', () => ({
  config: { apiUrl: 'https://api.example.com' },
}));

import { getBoatExtractedElements, getBoatDecompressedHtml } from '../boatSubmissionDomService';
import { apiService } from '../apiService';

describe('getBoatExtractedElements', () => {
  it('hits /api/submissions/admin/boats/:id/elements via getPaged with paging', async () => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ items: [], totalCount: 0 } as never);
    await getBoatExtractedElements(42);
    // Service unwraps PagedResult.items — request includes large pageSize so a
    // single fetch returns every tracked element for the DOM replay viewer.
    expect(apiService.getPaged).toHaveBeenCalledWith(
      '/api/submissions/admin/boats/42/elements',
      { page: 1, pageSize: 10000 },
    );
  });

  it('returns the extracted elements array unwrapped from PagedResult.items', async () => {
    const elements = [{ id: 1, kind: 'price' }, { id: 2, kind: 'title' }];
    vi.mocked(apiService.getPaged).mockResolvedValue({
      items: elements,
      totalCount: elements.length,
    } as never);
    await expect(getBoatExtractedElements(1)).resolves.toEqual(elements);
  });

  it('returns [] (does NOT throw) when getPaged throws', async () => {
    vi.mocked(apiService.getPaged).mockRejectedValue(new Error('denied'));
    await expect(getBoatExtractedElements(1)).resolves.toEqual([]);
  });

  it('returns [] when getPaged resolves without items', async () => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ totalCount: 0 } as never);
    await expect(getBoatExtractedElements(1)).resolves.toEqual([]);
  });
});

describe('getBoatDecompressedHtml', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('GETs the html endpoint with credentials, auth headers, and Accept: text/html', async () => {
    fetchMock.mockResolvedValue({ ok: true, text: async () => '<html>boat</html>' });

    await getBoatDecompressedHtml(7);

    expect(fetchMock).toHaveBeenCalledWith(
      'https://api.example.com/api/submissions/admin/boats/7/html',
      expect.objectContaining({
        credentials: 'include',
        headers: expect.objectContaining({
          Authorization: 'Bearer test-token',
          Accept: 'text/html',
        }),
      }),
    );
  });

  it('returns the decoded text body on success', async () => {
    fetchMock.mockResolvedValue({ ok: true, text: async () => '<body>X</body>' });
    await expect(getBoatDecompressedHtml(1)).resolves.toBe('<body>X</body>');
  });

  it('throws including the status code on non-OK', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 404 });
    await expect(getBoatDecompressedHtml(1)).rejects.toThrow(/404/);
  });
});
