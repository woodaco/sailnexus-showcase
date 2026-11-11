// Enrichment jobs admin store (Svelte 5 runes).
//
// Backs /admin/enrichment — paged job table, detail panel, and moderation
// actions. SignalR's `EnrichmentJobStatusChanged` event is funneled through
// `applyEvent()` to patch the local cache without a full refetch.

import * as enrichmentService from '$lib/services/enrichmentService';
import type { ApiResponse } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('EnrichmentStore');
import {
	type BoatEnrichmentJobDto,
	type EnrichmentJobFilter,
	type EnrichmentJobStatusEvent,
	type EnrichmentStatsDto,
	type StartEnrichmentRunRequest,
	EnrichmentStatus
} from '$lib/types/enrichment';

const DEFAULT_PAGE_SIZE = 25;

function defaultFilter(): EnrichmentJobFilter {
	return { page: 1, pageSize: DEFAULT_PAGE_SIZE };
}

class EnrichmentStore {
	jobs = $state<BoatEnrichmentJobDto[]>([]);
	page = $state(1);
	pageSize = $state(DEFAULT_PAGE_SIZE);
	totalCount = $state(0);
	totalPages = $state(0);
	filter = $state<EnrichmentJobFilter>(defaultFilter());
	selectedJob = $state<BoatEnrichmentJobDto | null>(null);
	stats = $state<EnrichmentStatsDto | null>(null);
	loading = $state(false);
	error = $state<string | null>(null);

	async refresh(filter?: Partial<EnrichmentJobFilter>): Promise<void> {
		if (filter) {
			this.filter = { ...this.filter, ...filter };
		}
		this.loading = true;
		this.error = null;
		try {
			const resp = await enrichmentService.listJobs(this.filter);
			if (resp.success && resp.data) {
				this.jobs = resp.data.items;
				this.page = resp.data.page;
				this.pageSize = resp.data.pageSize;
				this.totalCount = resp.data.totalCount;
				this.totalPages = resp.data.totalPages;
			} else {
				this.error = resp.error ?? 'Failed to load enrichment jobs';
			}
		} catch (e) {
			this.error = e instanceof Error ? e.message : 'Failed to load enrichment jobs';
		} finally {
			this.loading = false;
		}
	}

	async loadJob(id: number): Promise<BoatEnrichmentJobDto | null> {
		this.error = null;
		try {
			const resp = await enrichmentService.getJob(id);
			if (resp.success && resp.data) {
				this.selectedJob = resp.data;
				this.upsertJob(resp.data);
				return resp.data;
			}
			this.error = resp.error ?? `Failed to load job ${id}`;
			return null;
		} catch (e) {
			this.error = e instanceof Error ? e.message : `Failed to load job ${id}`;
			return null;
		}
	}

	async loadStats(from?: string, to?: string): Promise<void> {
		try {
			const resp = await enrichmentService.getStats(from, to);
			if (resp.success && resp.data) {
				this.stats = resp.data;
			}
		} catch (e) {
			log.debug('Stats fetch failed', { error: e });
		}
	}

	async start(req: StartEnrichmentRunRequest): Promise<BoatEnrichmentJobDto | null> {
		this.error = null;
		try {
			const resp = await enrichmentService.startEnrichment(req);
			if (resp.success && resp.data) {
				this.upsertJob(resp.data);
				this.totalCount += 1;
				return resp.data;
			}
			this.error = resp.error ?? 'Failed to start enrichment';
			return null;
		} catch (e) {
			this.error = e instanceof Error ? e.message : 'Failed to start enrichment';
			return null;
		}
	}

	async approve(id: number, matchId: number, notes?: string): Promise<BoatEnrichmentJobDto | null> {
		return this.mutate(() => enrichmentService.approveJob(id, { matchId, notes }));
	}

	async reject(id: number, reason: string): Promise<BoatEnrichmentJobDto | null> {
		return this.mutate(() => enrichmentService.rejectJob(id, { reason }));
	}

	async cancel(id: number): Promise<BoatEnrichmentJobDto | null> {
		return this.mutate(() => enrichmentService.cancelJob(id));
	}

	async retry(id: number): Promise<BoatEnrichmentJobDto | null> {
		return this.mutate(() => enrichmentService.retryJob(id));
	}

	private async mutate(
		call: () => Promise<ApiResponse<BoatEnrichmentJobDto>>
	): Promise<BoatEnrichmentJobDto | null> {
		this.error = null;
		try {
			const resp = await call();
			if (resp.success && resp.data) {
				this.upsertJob(resp.data);
				if (this.selectedJob && this.selectedJob.id === resp.data.id) {
					this.selectedJob = resp.data;
				}
				return resp.data;
			}
			this.error = resp.error ?? 'Enrichment action failed';
			return null;
		} catch (e) {
			this.error = e instanceof Error ? e.message : 'Enrichment action failed';
			return null;
		}
	}

	/**
	 * Apply a SignalR job-status event. If the job is already cached, patch
	 * it in place. Otherwise (unknown job) kick off a selective fetch so the
	 * table stays consistent when new jobs land from another session.
	 */
	applyEvent(evt: EnrichmentJobStatusEvent): void {
		const idx = this.jobs.findIndex((j) => j.id === evt.jobId);
		if (idx === -1) {
			void this.loadJob(evt.jobId);
			return;
		}
		const existing = this.jobs[idx];
		const patched: BoatEnrichmentJobDto = {
			...existing,
			status: evt.status,
			currentStage: evt.stage ?? existing.currentStage,
			moderation: evt.moderation ?? existing.moderation,
			failureReason: evt.failureReason ?? existing.failureReason,
			completedUtc:
				evt.status === EnrichmentStatus.Completed ||
				evt.status === EnrichmentStatus.Failed ||
				evt.status === EnrichmentStatus.Cancelled ||
				evt.status === EnrichmentStatus.DeadLettered
					? evt.timestampUtc
					: existing.completedUtc
		};
		this.jobs = this.jobs.map((j, i) => (i === idx ? patched : j));
		if (this.selectedJob && this.selectedJob.id === evt.jobId) {
			this.selectedJob = patched;
		}
	}

	selectJob(job: BoatEnrichmentJobDto | null): void {
		this.selectedJob = job;
	}

	setPage(page: number): void {
		this.filter = { ...this.filter, page };
		void this.refresh();
	}

	clearError(): void {
		this.error = null;
	}

	reset(): void {
		this.jobs = [];
		this.page = 1;
		this.pageSize = DEFAULT_PAGE_SIZE;
		this.totalCount = 0;
		this.totalPages = 0;
		this.filter = defaultFilter();
		this.selectedJob = null;
		this.stats = null;
		this.loading = false;
		this.error = null;
	}

	private upsertJob(job: BoatEnrichmentJobDto): void {
		const idx = this.jobs.findIndex((j) => j.id === job.id);
		if (idx === -1) {
			this.jobs = [job, ...this.jobs];
		} else {
			this.jobs = this.jobs.map((j, i) => (i === idx ? job : j));
		}
	}
}

export const enrichmentStore = new EnrichmentStore();
