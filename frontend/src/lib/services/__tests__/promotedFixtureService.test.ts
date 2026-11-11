vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
  },
}));

import {
  getPromotedFixtures,
  getPromotedFixture,
  invalidatePromotedFixture,
  retryPromotedFixture,
} from '../promotedFixtureService';
import { apiService } from '../apiService';

describe('getPromotedFixtures', () => {
  it('hits /api/admin/promoted-fixtures with no query params when params are empty', async () => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ items: [], totalCount: 0 } as never);
    await getPromotedFixtures();
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/admin/promoted-fixtures', {});
  });

  it('passes status, site, page, and pageSize as query params', async () => {
    vi.mocked(apiService.getPaged).mockResolvedValue({ items: [], totalCount: 0 } as never);
    await getPromotedFixtures({ status: 'active' as never, site: 'yachtworld', page: 2, pageSize: 25 });
    expect(apiService.getPaged).toHaveBeenCalledWith('/api/admin/promoted-fixtures', {
      status: 'active',
      site: 'yachtworld',
      page: 2,
      pageSize: 25,
    });
  });

  it('returns the normalized paged result on success', async () => {
    const paged = { items: [{ id: 1 }], totalCount: 1, page: 1, pageSize: 20, totalPages: 1 };
    vi.mocked(apiService.getPaged).mockResolvedValue(paged as never);
    await expect(getPromotedFixtures()).resolves.toEqual({
      items: [{ id: 1 }],
      totalCount: 1,
      page: 1,
      pageSize: 20,
      totalPages: 1,
      hasMore: false,
    });
  });

  it('propagates the error thrown by getPaged on failure', async () => {
    vi.mocked(apiService.getPaged).mockRejectedValue(new Error('denied'));
    await expect(getPromotedFixtures()).rejects.toThrow('denied');
  });
});

describe('getPromotedFixture', () => {
  it('hits /api/admin/promoted-fixtures/:id', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: { id: 7 } as never });
    await getPromotedFixture(7);
    expect(apiService.get).toHaveBeenCalledWith('/api/admin/promoted-fixtures/7');
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'gone' });
    await expect(getPromotedFixture(1)).rejects.toThrow('gone');
  });
});

describe('invalidatePromotedFixture', () => {
  it('POSTs the reason payload', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: undefined });
    await invalidatePromotedFixture(42, 'duplicate listing');
    expect(apiService.post).toHaveBeenCalledWith(
      '/api/admin/promoted-fixtures/42/invalidate',
      { reason: 'duplicate listing' },
    );
  });

  it('POSTs reason: undefined when omitted', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: undefined });
    await invalidatePromotedFixture(42);
    expect(apiService.post).toHaveBeenCalledWith(
      '/api/admin/promoted-fixtures/42/invalidate',
      { reason: undefined },
    );
  });

  it('throws on success: false with the API error message', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'forbidden' });
    await expect(invalidatePromotedFixture(1)).rejects.toThrow('forbidden');
  });
});

describe('retryPromotedFixture', () => {
  it('POSTs an empty body to the retry endpoint', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: true, data: undefined });
    await retryPromotedFixture(99);
    expect(apiService.post).toHaveBeenCalledWith('/api/admin/promoted-fixtures/99/retry', {});
  });

  it('throws on success: false', async () => {
    vi.mocked(apiService.post).mockResolvedValue({ success: false, error: 'server busy' });
    await expect(retryPromotedFixture(99)).rejects.toThrow('server busy');
  });
});
