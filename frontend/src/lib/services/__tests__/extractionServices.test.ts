/**
 * Tests for extraction services:
 * - extractionCaptureService (pipeline captures)
 * - extractionReviewService (review moderation)
 * - enrichmentReviewService (DOM capture / enrichment)
 */

// Mock the notifications store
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
  API_BASE_URL: 'http://localhost:5000',
}));

// Mock the subscriptionStore to prevent dynamic import issues
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    handleLimitError: vi.fn(),
  },
}));

import {
  getCaptures,
  getCaptureById,
  getCapturesByRunId,
  getStepDetail,
  getCaptureStats,
  compareCaptures,
  deleteCapture,
  bulkDeleteCaptures,
} from '../extractionCaptureService';

import {
  getPendingReviews,
  getReviews,
  getReviewById,
  approveReview,
  rejectReview,
  editReviewFields,
  bulkApprove,
  bulkReject,
  getReviewStats,
  getDomReplay,
  getScreenshot,
  getThumbnail,
  getExtractedElements,
  getFlaggedElements,
  hasDomReplay,
} from '../extractionReviewService';

import {
  getBoatExtractedElements,
} from '../boatSubmissionDomService';

import { apiService } from '../apiService';

// Helper to create a mock Response
function mockResponse(body: unknown, init?: ResponseInit): Response {
  const responseBody = typeof body === 'string' ? body : JSON.stringify(body);
  return new Response(responseBody, {
    status: init?.status ?? 200,
    statusText: init?.statusText ?? 'OK',
    headers: { 'Content-Type': 'application/json', ...(init?.headers as Record<string, string>) },
  });
}

// Wrap response body in the camelCase ApiResponse format that apiService unwraps
function apiResponse<T>(data: T): unknown {
  return { success: true, data };
}

function apiError(message: string, status = 400): ResponseInit {
  return { status, statusText: message };
}

describe('Extraction Services', () => {
  let fetchSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    (localStorage.getItem as ReturnType<typeof vi.fn>).mockClear();

    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });

    (apiService as unknown as { csrfToken: string }).csrfToken = 'test-csrf-token';
    // Drop the in-process GET dedupe cache so each test gets a fresh fetch
    // call. Without this, two tests hitting the same endpoint within the 5s
    // TTL share the first response and the second mock is ignored.
    apiService.invalidateCachedGets();
  });

  // extractionCaptureService
  describe('extractionCaptureService', () => {
    describe('getCaptures()', () => {
      it('fetches captures without filters', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ items: [], totalCount: 0 })));
        const result = await getCaptures();
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures'),
          expect.any(Object)
        );
        // getCaptures normalizes the PagedResult, filling page/pageSize with
        // defaults when the backend omits them.
        expect(result).toEqual({ items: [], totalCount: 0, page: 1, pageSize: 0 });
      });

      it('appends filter query parameters', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ items: [], totalCount: 0 })));
        await getCaptures({ domain: 'boats.com', page: 2, pageSize: 10 });
        const url = fetchSpy.mock.calls[0][0] as string;
        expect(url).toContain('domain=boats.com');
        expect(url).toContain('page=2');
        expect(url).toContain('pageSize=10');
      });

      it('throws on error response', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Server error' }, apiError('Server error', 500))
        );
        await expect(getCaptures()).rejects.toThrow();
      });
    });

    describe('getCaptureById()', () => {
      it('fetches a single capture by ID', async () => {
        const captureData = { id: 5, sourceUrl: 'http://example.com', domain: 'example.com' };
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse(captureData)));
        const result = await getCaptureById(5);
        expect(result).toEqual(captureData);
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/5'),
          expect.any(Object)
        );
      });

      it('throws when capture not found', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Not found' }, apiError('Not found', 404))
        );
        await expect(getCaptureById(999)).rejects.toThrow();
      });
    });

    describe('getCapturesByRunId()', () => {
      it('fetches captures for a specific scraper run', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse([{ id: 1 }, { id: 2 }])));
        const result = await getCapturesByRunId(10);
        expect(result).toHaveLength(2);
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/by-run/10'),
          expect.any(Object)
        );
      });
    });

    describe('getStepDetail()', () => {
      it('fetches step detail for a capture', async () => {
        const stepData = { id: 1, captureId: 5, stepNumber: 2, stageName: 'Extraction' };
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse(stepData)));
        const result = await getStepDetail(5, 2);
        expect(result.stageName).toBe('Extraction');
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/5/steps/2'),
          expect.any(Object)
        );
      });
    });

    describe('getCaptureStats()', () => {
      it('fetches stats without date filter', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ totalCaptures: 100 })));
        const result = await getCaptureStats();
        expect(result.totalCaptures).toBe(100);
        const url = fetchSpy.mock.calls[0][0] as string;
        expect(url).toContain('/api/extraction-captures/stats');
        expect(url).not.toContain('fromDate');
      });

      it('includes fromDate parameter when provided', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ totalCaptures: 50 })));
        await getCaptureStats('2025-01-01');
        const url = fetchSpy.mock.calls[0][0] as string;
        expect(url).toContain('fromDate=2025-01-01');
      });
    });

    describe('compareCaptures()', () => {
      it('fetches comparison between two captures', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ original: { id: 1 }, comparison: { id: 2 }, fieldDifferences: [] })));
        const result = await compareCaptures(1, 2);
        expect(result.original.id).toBe(1);
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/compare/1/2'),
          expect.any(Object)
        );
      });
    });

    describe('deleteCapture()', () => {
      it('sends DELETE request for a capture', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse(null)));
        await deleteCapture(7);
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/7'),
          expect.objectContaining({ method: 'DELETE' })
        );
      });

      it('throws on error', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Delete failed' }, apiError('Delete failed', 500))
        );
        await expect(deleteCapture(7)).rejects.toThrow();
      });
    });

    describe('bulkDeleteCaptures()', () => {
      it('sends POST with bulk delete options', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ deletedCount: 15 })));
        const result = await bulkDeleteCaptures({ olderThan: '2024-06-01', onlyFailed: true });
        expect(result.deletedCount).toBe(15);
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-captures/bulk-delete'),
          expect.objectContaining({ method: 'POST' })
        );
      });
    });
  });

  // extractionReviewService
  describe('extractionReviewService', () => {
    describe('getPendingReviews()', () => {
      it('fetches pending reviews', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ items: [], totalCount: 0 })));
        const result = await getPendingReviews();
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-reviews/pending'),
          expect.any(Object)
        );
        expect(result.totalCount).toBe(0);
      });

      it('appends filter parameters', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ items: [], totalCount: 0 })));
        await getPendingReviews({ status: 'Pending', domain: 'test.com', page: 1 });
        const url = fetchSpy.mock.calls[0][0] as string;
        expect(url).toContain('status=Pending');
        expect(url).toContain('domain=test.com');
      });
    });

    describe('getReviews()', () => {
      it('fetches all reviews', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ items: [{ id: 1 }], totalCount: 1 })));
        const result = await getReviews();
        expect(result.items).toHaveLength(1);
      });
    });

    describe('getReviewById()', () => {
      it('fetches a single review', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ id: 3, status: 'Pending' })));
        const result = await getReviewById(3);
        expect(result.id).toBe(3);
      });

      it('throws when review not found', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Not found' }, apiError('Not found', 404))
        );
        await expect(getReviewById(999)).rejects.toThrow();
      });
    });

    describe('approveReview()', () => {
      it('sends POST to approve endpoint', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ id: 1, status: 'Approved' })));
        const result = await approveReview(1, { reviewNotes: 'Looks good' });
        expect(result.status).toBe('Approved');
        expect(fetchSpy).toHaveBeenCalledWith(
          expect.stringContaining('/api/extraction-reviews/1/approve'),
          expect.objectContaining({ method: 'POST' })
        );
      });
    });

    describe('rejectReview()', () => {
      it('sends POST to reject endpoint', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ id: 2, status: 'Rejected' })));
        const result = await rejectReview(2, { reviewNotes: 'Bad data' });
        expect(result.status).toBe('Rejected');
      });
    });

    describe('editReviewFields()', () => {
      it('sends POST to edit endpoint', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ id: 3, fieldsEditedCount: 2 })));
        const result = await editReviewFields(3, { fieldCorrections: [] });
        expect(result.fieldsEditedCount).toBe(2);
      });
    });

    describe('bulkApprove()', () => {
      it('sends POST with review IDs', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ affectedCount: 3 })));
        const result = await bulkApprove([1, 2, 3], 'Batch approved');
        expect(result.affectedCount).toBe(3);
      });
    });

    describe('bulkReject()', () => {
      it('sends POST with review IDs and notes', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ affectedCount: 2 })));
        const result = await bulkReject([4, 5], 'Low quality batch');
        expect(result.affectedCount).toBe(2);
      });
    });

    describe('getReviewStats()', () => {
      it('fetches review statistics', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ totalPending: 10, totalApproved: 50 })));
        const result = await getReviewStats();
        expect(result.totalPending).toBe(10);
      });
    });

    describe('getDomReplay()', () => {
      it('fetches DOM replay data for a capture', async () => {
        const replayData = { id: 1, extractionCaptureId: 5, fullHtmlBase64: 'abc123' };
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse(replayData)));
        const result = await getDomReplay(5);
        expect(result.extractionCaptureId).toBe(5);
      });
    });

    describe('getScreenshot()', () => {
      it('returns screenshot base64 string', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ screenshotBase64: 'base64data' })));
        const result = await getScreenshot(5);
        expect(result).toBe('base64data');
      });
    });

    describe('getThumbnail()', () => {
      it('returns thumbnail base64 string', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ thumbnailBase64: 'thumbdata' })));
        const result = await getThumbnail(5);
        expect(result).toBe('thumbdata');
      });
    });

    describe('getExtractedElements()', () => {
      it('returns array of extracted elements unwrapped from PagedResult', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse(apiResponse({ items: [{ fieldName: 'price', value: '50000' }], totalCount: 1 }))
        );
        const result = await getExtractedElements(5);
        expect(result).toHaveLength(1);
        expect(result[0].fieldName).toBe('price');
      });
    });

    describe('getFlaggedElements()', () => {
      it('returns array of flagged elements unwrapped from PagedResult', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse(apiResponse({ items: [{ fieldName: 'year', reason: 'suspicious' }], totalCount: 1 }))
        );
        const result = await getFlaggedElements(5);
        expect(result).toHaveLength(1);
      });
    });

    describe('hasDomReplay()', () => {
      it('returns true when DOM replay exists', async () => {
        fetchSpy.mockResolvedValueOnce(mockResponse(apiResponse({ hasDomReplay: true })));
        const result = await hasDomReplay(5);
        expect(result).toBe(true);
      });

      it('returns false when API fails', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Not found' }, apiError('Not found', 404))
        );
        const result = await hasDomReplay(999);
        expect(result).toBe(false);
      });
    });
  });

  // boatSubmissionDomService
  describe('boatSubmissionDomService', () => {
    describe('getBoatExtractedElements()', () => {
      it('returns extracted elements for a boat unwrapped from PagedResult', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse(apiResponse({ items: [{ fieldName: 'price', value: '$25,000' }], totalCount: 1 }))
        );
        const result = await getBoatExtractedElements(42);
        expect(result).toHaveLength(1);
        expect(result[0].fieldName).toBe('price');
      });

      it('returns empty array when no elements found', async () => {
        fetchSpy.mockResolvedValueOnce(
          mockResponse({ message: 'Not found' }, apiError('Not found', 404))
        );
        const result = await getBoatExtractedElements(999);
        expect(result).toEqual([]);
      });
    });
  });
});
