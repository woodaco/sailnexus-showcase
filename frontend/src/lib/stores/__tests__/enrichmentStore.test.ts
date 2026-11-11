// Tests for enrichmentStore

import { describe, it, expect, beforeEach, vi } from 'vitest';

vi.mock('$lib/services/apiService', () => ({
	apiService: {
		get: vi.fn(),
		post: vi.fn()
	}
}));

vi.mock('$lib/utils/logger', () => ({
	logger: {
		info: vi.fn(),
		warn: vi.fn(),
		error: vi.fn(),
		debug: vi.fn(),
		scoped: vi.fn(() => ({
			info: vi.fn(),
			warn: vi.fn(),
			error: vi.fn(),
			debug: vi.fn()
		}))
	}
}));

import { apiService } from '$lib/services/apiService';
import { enrichmentStore } from '../enrichmentStore.svelte';
import {
	EnrichmentPriority,
	EnrichmentScope,
	EnrichmentStage,
	EnrichmentStatus,
	type BoatEnrichmentJobDto,
	type EnrichmentJobStatusEvent
} from '$lib/types/enrichment';

const mockedApi = vi.mocked(apiService);

function makeJob(overrides: Partial<BoatEnrichmentJobDto> = {}): BoatEnrichmentJobDto {
	return {
		id: 1,
		scope: EnrichmentScope.SingleBoat,
		status: EnrichmentStatus.Queued,
		priority: EnrichmentPriority.Normal,
		createdUtc: '2026-04-20T00:00:00Z',
		attemptCount: 0,
		maxAttempts: 3,
		isRetryable: true,
		matchCount: 0,
		...overrides
	};
}

describe('enrichmentStore', () => {
	beforeEach(() => {
		enrichmentStore.reset();
		vi.clearAllMocks();
	});

	it('refresh() populates jobs and pagination on success', async () => {
		mockedApi.get.mockResolvedValueOnce({
			success: true,
			data: {
				items: [makeJob({ id: 10 }), makeJob({ id: 11 })],
				page: 1,
				pageSize: 25,
				totalCount: 2,
				totalPages: 1
			}
		});

		await enrichmentStore.refresh();

		expect(enrichmentStore.jobs).toHaveLength(2);
		expect(enrichmentStore.totalCount).toBe(2);
		expect(enrichmentStore.page).toBe(1);
		expect(enrichmentStore.error).toBeNull();
	});

	it('start() upserts the returned job and bumps totalCount', async () => {
		mockedApi.post.mockResolvedValueOnce({
			success: true,
			data: makeJob({ id: 42 })
		});

		const result = await enrichmentStore.start({
			scope: EnrichmentScope.Model,
			make: 'Catalina',
			model: '30',
			priority: EnrichmentPriority.Normal,
			forceRefresh: false
		});

		expect(result?.id).toBe(42);
		expect(enrichmentStore.jobs.find((j) => j.id === 42)).toBeDefined();
		expect(enrichmentStore.totalCount).toBe(1);
	});

	it('applyEvent() patches an existing job in place without refetching', async () => {
		// Seed the store.
		mockedApi.get.mockResolvedValueOnce({
			success: true,
			data: {
				items: [makeJob({ id: 7, status: EnrichmentStatus.Running })],
				page: 1,
				pageSize: 25,
				totalCount: 1,
				totalPages: 1
			}
		});
		await enrichmentStore.refresh();
		mockedApi.get.mockClear();

		const evt: EnrichmentJobStatusEvent = {
			jobId: 7,
			scope: EnrichmentScope.SingleBoat,
			status: EnrichmentStatus.AwaitingModeration,
			stage: EnrichmentStage.Validation,
			timestampUtc: '2026-04-21T00:00:00Z'
		};

		enrichmentStore.applyEvent(evt);

		const patched = enrichmentStore.jobs.find((j) => j.id === 7);
		expect(patched?.status).toBe(EnrichmentStatus.AwaitingModeration);
		expect(patched?.currentStage).toBe(EnrichmentStage.Validation);
		expect(mockedApi.get).not.toHaveBeenCalled();
	});

	it('applyEvent() with unknown jobId triggers a selective fetch', async () => {
		mockedApi.get.mockResolvedValueOnce({
			success: true,
			data: makeJob({ id: 99, status: EnrichmentStatus.Running })
		});

		enrichmentStore.applyEvent({
			jobId: 99,
			scope: EnrichmentScope.SingleBoat,
			status: EnrichmentStatus.Running,
			timestampUtc: '2026-04-22T00:00:00Z'
		});

		// applyEvent kicks off an async fetch; wait one tick for it to settle.
		await Promise.resolve();
		await Promise.resolve();

		expect(mockedApi.get).toHaveBeenCalledWith('/api/boatenrichment/jobs/99');
	});
});
