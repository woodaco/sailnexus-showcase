vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
  },
}));

import {
  startEnrichment,
  listJobs,
  getJob,
  approveJob,
  rejectJob,
  cancelJob,
  retryJob,
  getStats,
} from '../enrichmentService';
import { apiService } from '../apiService';

describe('enrichmentService — endpoint URLs', () => {
  beforeEach(() => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: undefined });
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: undefined });
  });

  it('startEnrichment POSTs to /api/boatenrichment/jobs', async () => {
    await startEnrichment({ scope: 'SingleBoat' as never, boatId: 1 } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/boatenrichment/jobs', { scope: 'SingleBoat', boatId: 1 });
  });

  it('getJob GETs /api/boatenrichment/jobs/:id', async () => {
    await getJob(42);
    expect(apiService.get).toHaveBeenCalledWith('/api/boatenrichment/jobs/42');
  });

  it('approveJob POSTs to /api/boatenrichment/jobs/:id/approve with the body', async () => {
    await approveJob(7, { matchId: 'abc', notes: 'ok' } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/boatenrichment/jobs/7/approve', { matchId: 'abc', notes: 'ok' });
  });

  it('rejectJob POSTs to /api/boatenrichment/jobs/:id/reject with the body', async () => {
    await rejectJob(7, { reason: 'wrong match' } as never);
    expect(apiService.post).toHaveBeenCalledWith('/api/boatenrichment/jobs/7/reject', { reason: 'wrong match' });
  });

  it('cancelJob POSTs to /api/boatenrichment/jobs/:id/cancel', async () => {
    await cancelJob(7);
    expect(apiService.post).toHaveBeenCalledWith('/api/boatenrichment/jobs/7/cancel');
  });

  it('retryJob POSTs to /api/boatenrichment/jobs/:id/retry', async () => {
    await retryJob(7);
    expect(apiService.post).toHaveBeenCalledWith('/api/boatenrichment/jobs/7/retry');
  });
});

describe('listJobs query string', () => {
  beforeEach(() => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: undefined });
  });

  it('always includes page + pageSize even when no filter is supplied', async () => {
    await listJobs({ page: 1, pageSize: 25 } as never);
    const url = vi.mocked(apiService.get).mock.calls[0][0];
    expect(url).toMatch(/page=1/);
    expect(url).toMatch(/pageSize=25/);
  });

  it('encodes scope/status/moderation/boatId/boatListingId/from/to when provided', async () => {
    await listJobs({
      scope: 'Listing',
      status: 'Pending',
      moderation: 'AwaitingModeration',
      boatId: 11,
      boatListingId: 99,
      from: '2026-01-01',
      to: '2026-02-01',
      page: 2,
      pageSize: 50,
    } as never);
    const url = vi.mocked(apiService.get).mock.calls[0][0];
    expect(url).toContain('scope=Listing');
    expect(url).toContain('status=Pending');
    expect(url).toContain('moderation=AwaitingModeration');
    expect(url).toContain('boatId=11');
    expect(url).toContain('boatListingId=99');
    expect(url).toContain('from=2026-01-01');
    expect(url).toContain('to=2026-02-01');
    expect(url).toContain('page=2');
    expect(url).toContain('pageSize=50');
  });

  it('skips optional fields that are undefined', async () => {
    await listJobs({ page: 1, pageSize: 10 } as never);
    const url = vi.mocked(apiService.get).mock.calls[0][0];
    expect(url).not.toContain('scope=');
    expect(url).not.toContain('status=');
    expect(url).not.toContain('moderation=');
    expect(url).not.toContain('boatId=');
    expect(url).not.toContain('boatListingId=');
    expect(url).not.toContain('from=');
    expect(url).not.toContain('to=');
  });
});

describe('getStats', () => {
  beforeEach(() => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: undefined });
  });

  it('hits /api/boatenrichment/stats with no query string when no range is passed', async () => {
    await getStats();
    expect(apiService.get).toHaveBeenCalledWith('/api/boatenrichment/stats');
  });

  it('appends from when only from is provided', async () => {
    await getStats('2026-01-01');
    expect(apiService.get).toHaveBeenCalledWith('/api/boatenrichment/stats?from=2026-01-01');
  });

  it('appends both from and to when both are provided', async () => {
    await getStats('2026-01-01', '2026-02-01');
    const url = vi.mocked(apiService.get).mock.calls[0][0];
    expect(url).toContain('from=2026-01-01');
    expect(url).toContain('to=2026-02-01');
  });
});

