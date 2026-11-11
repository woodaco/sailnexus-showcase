vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
    delete: vi.fn(),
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
import { apiService } from '../apiService';

describe('getCaptures', () => {
  beforeEach(() => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ items: [], totalCount: 0 } as never);
  });

  it('hits /api/extraction-captures with an all-undefined params object when filter is empty', async () => {
    await getCaptures();
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/extraction-captures', {
      scraperRunId: undefined,
      scraperConfigurationId: undefined,
      domain: undefined,
      extractionSuccess: undefined,
      qualityLevel: undefined,
      fromDate: undefined,
      toDate: undefined,
      page: undefined,
      pageSize: undefined,
      sortBy: undefined,
      sortDescending: undefined,
    });
  });

  it('passes every supplied filter through to getPaged', async () => {
    await getCaptures({
      scraperRunId: 7,
      scraperConfigurationId: 11,
      domain: 'yachtworld.com',
      extractionSuccess: true,
      qualityLevel: 'high' as never,
      fromDate: '2026-01-01',
      toDate: '2026-02-01',
      page: 2,
      pageSize: 50,
      sortBy: 'capturedAt' as never,
      sortDescending: false,
    } as never);

    expect(apiService.getPaged).toHaveBeenCalledWith('/api/extraction-captures', {
      scraperRunId: 7,
      scraperConfigurationId: 11,
      domain: 'yachtworld.com',
      extractionSuccess: true,
      qualityLevel: 'high',
      fromDate: '2026-01-01',
      toDate: '2026-02-01',
      page: 2,
      pageSize: 50,
      sortBy: 'capturedAt',
      sortDescending: false,
    });
  });

  it('passes extractionSuccess: false through (boolean false is preserved)', async () => {
    await getCaptures({ extractionSuccess: false } as never);
    const params = vi.mocked(apiService.getPaged).mock.calls[0][1] as Record<string, unknown>;
    expect(params.extractionSuccess).toBe(false);
  });

  it('returns the normalized paged result on success', async () => {
    const paged = { items: [{ id: 1 }], totalCount: 1, page: 1, pageSize: 20 };
    vi.mocked(apiService.getPaged).mockResolvedValue(paged as never);
    await expect(getCaptures()).resolves.toEqual({
      items: [{ id: 1 }],
      totalCount: 1,
      page: 1,
      pageSize: 20,
    });
  });

  it('propagates the error thrown by getPaged on failure', async () => {
    vi.mocked(apiService.getPaged).mockRejectedValue(new Error('denied'));
    await expect(getCaptures()).rejects.toThrow('denied');
  });
});

describe('getCaptureById', () => {
  it('hits /api/extraction-captures/:id', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: { id: 7 } as never });
    await getCaptureById(7);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/7');
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: false });
    await expect(getCaptureById(1)).rejects.toThrow(/Failed to fetch capture/);
  });
});

describe('getCapturesByRunId', () => {
  it('hits /api/extraction-captures/by-run/:runId', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: [] as never });
    await getCapturesByRunId(99);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/by-run/99');
  });
});

describe('getStepDetail', () => {
  it('hits /api/extraction-captures/:captureId/steps/:stepNumber', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: {} as never });
    await getStepDetail(42, 3);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/42/steps/3');
  });
});

describe('getCaptureStats', () => {
  it('hits the bare /stats endpoint when no fromDate is supplied', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: {} as never });
    await getCaptureStats();
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/stats');
  });

  it('appends fromDate when supplied', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: {} as never });
    await getCaptureStats('2026-01-15');
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/stats?fromDate=2026-01-15');
  });
});

describe('compareCaptures', () => {
  it('hits /api/extraction-captures/compare/:a/:b', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: {} as never });
    await compareCaptures(1, 2);
    expect(apiService.get).toHaveBeenCalledWith('/api/extraction-captures/compare/1/2');
  });
});

describe('deleteCapture', () => {
  it('DELETEs /api/extraction-captures/:id', async () => {
    vi.mocked(apiService.delete).mockResolvedValue({ success: true, data: undefined });
    await deleteCapture(99);
    expect(apiService.delete).toHaveBeenCalledWith('/api/extraction-captures/99');
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.delete).mockResolvedValue({ success: false, error: 'forbidden' });
    await expect(deleteCapture(99)).rejects.toThrow('forbidden');
  });
});

describe('bulkDeleteCaptures', () => {
  it('POSTs the full options payload', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: { deletedCount: 5 } as never });

    await bulkDeleteCaptures({
      olderThan: '2026-01-01',
      domain: 'yachtworld.com',
      onlyFailed: true,
    });

    expect(apiService.post).toHaveBeenCalledWith('/api/extraction-captures/bulk-delete', {
      olderThan: '2026-01-01',
      domain: 'yachtworld.com',
      onlyFailed: true,
    });
  });

  it('returns { deletedCount } on success', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: { deletedCount: 7 } as never });
    await expect(bulkDeleteCaptures({})).resolves.toEqual({ deletedCount: 7 });
  });

  it('passes undefined values through (does not strip them)', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: { deletedCount: 0 } as never });
    await bulkDeleteCaptures({});
    const body = vi.mocked(apiService.post).mock.calls[0][1] as Record<string, unknown>;
    expect(body).toEqual({ olderThan: undefined, domain: undefined, onlyFailed: undefined });
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'busy' });
    await expect(bulkDeleteCaptures({})).rejects.toThrow('busy');
  });
});
