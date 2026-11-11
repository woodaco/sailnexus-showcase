import { describe, it, expect, vi, beforeEach } from 'vitest';
import {
	startRun,
	getRun,
	cancelRun,
	listRuns,
	getLeaderboard,
	listCaptureSources,
	listFixtureSources,
	listModelOptions,
	startBatch,
	getBatch
} from '../modelLabService';

vi.mock('../apiService', () => ({
	apiService: {
		get: vi.fn(),
		getPaged: vi.fn(),
		post: vi.fn()
	}
}));

import { apiService } from '../apiService';
const mockedGet = apiService.get as ReturnType<typeof vi.fn>;
const mockedGetPaged = apiService.getPaged as ReturnType<typeof vi.fn>;
const mockedPost = apiService.post as ReturnType<typeof vi.fn>;

function ok<T>(data: T) {
	return { success: true, data };
}

function fail(error = 'boom') {
	return { success: false, error };
}

beforeEach(() => {
	mockedGet.mockReset();
	mockedGetPaged.mockReset();
	mockedPost.mockReset();
});

describe('modelLabService', () => {
	describe('startRun', () => {
		it('POSTs /api/model-lab/runs and unwraps data', async () => {
			mockedPost.mockResolvedValue(ok({ runId: 42 }));
			const result = await startRun({ templateKey: 'k' } as never);
			expect(mockedPost).toHaveBeenCalledWith('/api/model-lab/runs', { templateKey: 'k' });
			expect(result).toEqual({ runId: 42 });
		});

		it('throws with backend error message on failure', async () => {
			mockedPost.mockResolvedValue(fail('queue full'));
			await expect(startRun({} as never)).rejects.toThrow('queue full');
		});

		it('throws default message when neither success nor error provided', async () => {
			mockedPost.mockResolvedValue({ success: true, data: undefined });
			await expect(startRun({} as never)).rejects.toThrow('Failed to start Model Lab run');
		});
	});

	describe('getRun + cancelRun', () => {
		it('getRun GETs /api/model-lab/runs/{id}', async () => {
			mockedGet.mockResolvedValue(ok({ id: 7 }));
			await getRun(7);
			expect(mockedGet).toHaveBeenCalledWith('/api/model-lab/runs/7');
		});

		it('cancelRun POSTs to {id}/cancel with empty body, returns void', async () => {
			mockedPost.mockResolvedValue({ success: true });
			await cancelRun(7);
			expect(mockedPost).toHaveBeenCalledWith('/api/model-lab/runs/7/cancel', {});
		});

		it('cancelRun throws on backend failure', async () => {
			mockedPost.mockResolvedValue(fail('not found'));
			await expect(cancelRun(7)).rejects.toThrow('not found');
		});
	});

	describe('listRuns paging', () => {
		// listRuns now delegates query-string composition to apiService.getPaged,
		// which receives the raw filters object (it drops empty/undefined/null
		// internally). The service just forwards filters through.
		it('calls getPaged with the runs endpoint and an empty filters object', async () => {
			mockedGetPaged.mockResolvedValue(
				{ items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0, hasMore: false }
			);
			await listRuns({});
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/runs', {});
		});

		it('forwards non-empty filters to getPaged', async () => {
			mockedGetPaged.mockResolvedValue(
				{ items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0, hasMore: false }
			);
			await listRuns({ page: 2, pageSize: 50, sourceType: 'capture' });
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/runs', {
				page: 2,
				pageSize: 50,
				sourceType: 'capture'
			});
		});

		it('forwards filters verbatim, including empty-string values', async () => {
			mockedGetPaged.mockResolvedValue(
				{ items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0, hasMore: false }
			);
			await listRuns({ templateKey: '', modelId: 'qwen' } as never);
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/runs', {
				templateKey: '',
				modelId: 'qwen'
			});
		});
	});

	describe('getLeaderboard', () => {
		// getLeaderboard now delegates to apiService.getPaged, forwarding the
		// filters object verbatim (getPaged drops empty values internally) and
		// returns result.items.
		it('calls getPaged for /leaderboard with the filters and returns items', async () => {
			mockedGetPaged.mockResolvedValue({
				items: [{ modelId: 'a' }],
				totalCount: 1,
				page: 1,
				pageSize: 25,
				totalPages: 1,
				hasMore: false
			});
			const result = await getLeaderboard({ templateKey: 'boat-spec', minRuns: 5 });
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/leaderboard', {
				templateKey: 'boat-spec',
				minRuns: 5
			});
			expect(result).toEqual([{ modelId: 'a' }]);
		});

		it('calls getPaged with an empty filters object when filters are omitted', async () => {
			mockedGetPaged.mockResolvedValue({
				items: [],
				totalCount: 0,
				page: 1,
				pageSize: 25,
				totalPages: 0,
				hasMore: false
			});
			const result = await getLeaderboard();
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/leaderboard', {});
			expect(result).toEqual([]);
		});
	});

	describe('listCaptureSources', () => {
		it('calls getPaged for /sources/captures with the filters', async () => {
			mockedGetPaged.mockResolvedValue(
				{ items: [], totalCount: 0, page: 1, pageSize: 25, totalPages: 0, hasMore: false }
			);
			await listCaptureSources({ page: 1, pageSize: 25 });
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/sources/captures', {
				page: 1,
				pageSize: 25
			});
		});
	});

	describe('listFixtureSources', () => {
		it('encodes special characters in the search param', async () => {
			mockedGet.mockResolvedValue(ok([]));
			await listFixtureSources('San Francisco & Bay');
			const url = mockedGet.mock.calls[0][0] as string;
			expect(url).toContain('search=San%20Francisco%20%26%20Bay');
		});

		it('omits search when blank/whitespace-only', async () => {
			mockedGet.mockResolvedValue(ok([]));
			await listFixtureSources('   ');
			expect(mockedGet).toHaveBeenCalledWith('/api/model-lab/sources/fixtures');
		});

		it('omits search when undefined', async () => {
			mockedGet.mockResolvedValue(ok([]));
			await listFixtureSources();
			expect(mockedGet).toHaveBeenCalledWith('/api/model-lab/sources/fixtures');
		});
	});

	describe('listModelOptions', () => {
		// listModelOptions now delegates to apiService.getPaged, passing the
		// capability via the params object (not a querystring) and returning
		// result.items.
		it('defaults capability to "text"', async () => {
			mockedGetPaged.mockResolvedValue({
				items: [],
				totalCount: 0,
				page: 1,
				pageSize: 25,
				totalPages: 0,
				hasMore: false
			});
			await listModelOptions();
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/models', { capability: 'text' });
		});

		it('passes the requested capability through and returns items', async () => {
			mockedGetPaged.mockResolvedValue({
				items: [{ modelId: 'm1' }],
				totalCount: 1,
				page: 1,
				pageSize: 25,
				totalPages: 1,
				hasMore: false
			});
			const result = await listModelOptions('vision');
			expect(mockedGetPaged).toHaveBeenCalledWith('/api/model-lab/models', {
				capability: 'vision'
			});
			expect(result).toEqual([{ modelId: 'm1' }]);
		});
	});

	describe('startBatch + getBatch', () => {
		it('startBatch POSTs to /runs/batch', async () => {
			mockedPost.mockResolvedValue(ok({ batchId: 99 }));
			const result = await startBatch({ runs: [] } as never);
			expect(mockedPost).toHaveBeenCalledWith('/api/model-lab/runs/batch', { runs: [] });
			expect(result).toEqual({ batchId: 99 });
		});

		it('getBatch GETs /batches/{batchId}', async () => {
			mockedGet.mockResolvedValue(ok({ id: 99 }));
			await getBatch(99);
			expect(mockedGet).toHaveBeenCalledWith('/api/model-lab/batches/99');
		});
	});
});
