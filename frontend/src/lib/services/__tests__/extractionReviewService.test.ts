vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
    getAuthHeaders: vi.fn(() => ({ Authorization: 'Bearer tk' })),
  },
}));

vi.mock('$lib/config', () => ({
  config: { apiUrl: 'https://api.example.com' },
}));

import {
  getPendingReviews,
  getReviews,
  getReviewById,
  getReviewByCaptureId,
  approveReview,
  rejectReview,
  editReviewFields,
  bulkApprove,
  bulkReject,
  getReviewStats,
  getDomReplay,
  getScreenshot,
  getThumbnail,
  getDecompressedHtml,
  getExtractedElements,
  getFlaggedElements,
  hasDomReplay,
} from '../extractionReviewService';
import { apiService } from '../apiService';

const okResponse = (data: unknown) => ({ success: true as const, data: data as never });

describe('listing endpoints', () => {
  beforeEach(() => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ items: [], totalCount: 0 } as never);
  });

  it('getPendingReviews hits the /pending route with empty params when filter is empty', async () => {
    await getPendingReviews();
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/extraction-reviews/pending', {});
  });

  it('getPendingReviews passes the supplied filter through as params', async () => {
    await getPendingReviews({
      status: 'pending' as never,
      qualityLevel: 'high' as never,
      domain: 'yachtworld.com',
      fromDate: '2026-01-01',
      toDate: '2026-02-01',
      page: 2,
      pageSize: 50,
      sortBy: 'createdAt' as never,
      sortDescending: false,
    } as never);
    // filterToParams flattens through URLSearchParams, so every value is a string.
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/extraction-reviews/pending', {
      status: 'pending',
      qualityLevel: 'high',
      domain: 'yachtworld.com',
      fromDate: '2026-01-01',
      toDate: '2026-02-01',
      page: '2',
      pageSize: '50',
      sortBy: 'createdAt',
      sortDescending: 'false',
    });
  });

  it('getReviews hits the bare list endpoint', async () => {
    await getReviews();
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/extraction-reviews', {});
  });
});

describe('per-id GETs', () => {
  it('getReviewById hits /api/extraction-reviews/:id', async () => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({ id: 1 }));
    await getReviewById(1);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-reviews/1');
  });

  it('getReviewByCaptureId hits /api/extraction-reviews/by-capture/:captureId', async () => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({ id: 1 }));
    await getReviewByCaptureId(99);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-reviews/by-capture/99');
  });
});

describe('moderation actions', () => {
  beforeEach(() => {
    vi.mocked(apiService.post).mockResolvedValue(okResponse({ id: 1 }));
  });

  it('approveReview POSTs the request body', async () => {
    await approveReview(7, { notes: 'looks good' } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/7/approve', { notes: 'looks good' });
  });

  it('rejectReview POSTs the request body', async () => {
    await rejectReview(7, { reason: 'wrong fields' } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/7/reject', { reason: 'wrong fields' });
  });

  it('editReviewFields POSTs to /:id/edit', async () => {
    await editReviewFields(7, { fields: { title: 'X' } } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/7/edit', { fields: { title: 'X' } });
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.post).mockResolvedValueOnce({ success: false, error: 'forbidden' });
    await expect(approveReview(1, {} as never)).rejects.toThrow('forbidden');
  });
});

describe('bulk actions', () => {
  beforeEach(() => {
    vi.mocked(apiService.post).mockResolvedValue(okResponse({ affectedCount: 3 }));
  });

  it('bulkApprove defaults promoteToFixtures to false when omitted', async () => {
    await bulkApprove([1, 2, 3]);
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/bulk-approve', {
      reviewIds: [1, 2, 3],
      notes: undefined,
      promoteToFixtures: false,
    });
  });

  it('bulkApprove honours an explicit promoteToFixtures: true', async () => {
    await bulkApprove([1], 'mass approve', true);
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/bulk-approve', {
      reviewIds: [1],
      notes: 'mass approve',
      promoteToFixtures: true,
    });
  });

  it('bulkReject POSTs reviewIds + notes', async () => {
    await bulkReject([1, 2], 'bad data');
    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-reviews/bulk-reject', {
      reviewIds: [1, 2],
      notes: 'bad data',
    });
  });

  it('returns { affectedCount }', async () => {
    await expect(bulkApprove([1])).resolves.toEqual({ affectedCount: 3 });
  });
});

describe('getReviewStats', () => {
  beforeEach(() => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({ pendingCount: 5 }));
  });

  it('hits the bare /stats route when no fromDate is supplied', async () => {
    await getReviewStats();
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-reviews/stats');
  });

  it('appends fromDate when supplied', async () => {
    await getReviewStats('2026-01-01');
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-reviews/stats?fromDate=2026-01-01');
  });
});

describe('DOM replay endpoints', () => {
  beforeEach(() => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({}));
  });

  it('getDomReplay hits /api/extraction-captures/:id/dom-replay', async () => {
    await getDomReplay(1);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/1/dom-replay');
  });

  it('getScreenshot returns the unwrapped base64 string', async () => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({ screenshotBase64: 'AAAA' }));
    await expect(getScreenshot(1)).resolves.toBe('AAAA');
  });

  it('getThumbnail returns the unwrapped base64 string', async () => {
    vi.mocked(apiService.get).mockResolvedValue(okResponse({ thumbnailBase64: 'BBBB' }));
    await expect(getThumbnail(1)).resolves.toBe('BBBB');
  });

  it('getExtractedElements / getFlaggedElements return unwrapped arrays', async () => {
    vi.mocked(apiService.getPaged).mockResolvedValueOnce({ items: [{ id: 1 }], totalCount: 1 } as never);
    await expect(getExtractedElements(1)).resolves.toEqual([{ id: 1 }]);
    expect(apiService.getPaged).toHaveBeenCalledWith(
      '/api/extraction-captures/1/elements',
      { page: 1, pageSize: 10000 },
    );
    vi.mocked(apiService.getPaged).mockResolvedValueOnce({ items: [{ id: 2 }], totalCount: 1 } as never);
    await expect(getFlaggedElements(1)).resolves.toEqual([{ id: 2 }]);
    expect(apiService.getPaged).toHaveBeenCalledWith(
      '/api/extraction-captures/1/elements/flagged',
      { page: 1, pageSize: 10000 },
    );
  });

  describe('hasDomReplay', () => {
    it('returns the boolean from the response', async () => {
      vi.mocked(apiService.get).mockResolvedValue(okResponse({ hasDomReplay: true }));
      await expect(hasDomReplay(1)).resolves.toBe(true);
    });

    it('returns false (does NOT throw) when the API returns success: false', async () => {
      vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'gone' });
      await expect(hasDomReplay(1)).resolves.toBe(false);
    });
  });
});

describe('getDecompressedHtml', () => {
  let fetchMock: ReturnType<typeof vi.fn>;
  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('GETs the html endpoint with credentials, auth headers, and Accept: text/html', async () => {
    fetchMock.mockResolvedValue({ ok: true, text: async () => '<html>x</html>' });
    await getDecompressedHtml(1);
    expect(fetchMock).toHaveBeenCalledWith(
      'https://api.example.com/api/extraction-captures/1/html',
      expect.objectContaining({
        credentials: 'include',
        headers: expect.objectContaining({ Authorization: 'Bearer tk', Accept: 'text/html' }),
      }),
    );
  });

  it('returns the body text on success', async () => {
    fetchMock.mockResolvedValue({ ok: true, text: async () => '<body/>' });
    await expect(getDecompressedHtml(1)).resolves.toBe('<body/>');
  });

  it('throws including the status code on non-OK', async () => {
    fetchMock.mockResolvedValue({ ok: false, status: 410 });
    await expect(getDecompressedHtml(1)).rejects.toThrow(/410/);
  });
});
