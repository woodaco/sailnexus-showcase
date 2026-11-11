<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { enrichmentStore } from '$lib/stores/enrichmentStore.svelte';
	import EnrichmentJobsTable from '$lib/components/admin/enrichment/EnrichmentJobsTable.svelte';
	import JobDetailPanel from '$lib/components/admin/enrichment/JobDetailPanel.svelte';
	import StageDurationPanel from '$lib/components/admin/enrichment/StageDurationPanel.svelte';
	import { Tabs, TabsContent, TabsList, TabsTrigger } from '$lib/components/ui/tabs';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { ScraperHubMethods } from '$lib/constants/signalr';
	import {
		EnrichmentStatus,
		type BoatEnrichmentJobDto,
		type EnrichmentJobFilter,
		type EnrichmentJobStatusEvent
	} from '$lib/types/enrichment';
	import {
		apiService,
		type BulkEnrichmentResultDto,
		type BulkEnrichmentFailureDto
	} from '$lib/services/apiService';
	import { Button } from '$lib/components/ui/button';
	import { logger } from '$lib/utils/logger';
	import { showPrompt } from '$lib/stores/confirmDialog.svelte';

	let busy = $state(false);
	let selectedIds = $state<Set<number>>(new Set());
	let bulkRunning = $state(false);
	let bulkResult = $state<BulkEnrichmentResultDto | null>(null);
	let bulkBanner = $state<string | null>(null);
	let activeTab = $state<'jobs' | 'durations'>('jobs');

	const moderatableJobs = $derived(
		enrichmentStore.jobs.filter(
			(j) => j.status === EnrichmentStatus.AwaitingModeration
		)
	);

	const selectedJobs = $derived(
		moderatableJobs.filter((j) => selectedIds.has(j.id))
	);

	const allOnPageSelected = $derived(
		moderatableJobs.length > 0 &&
			moderatableJobs.every((j) => selectedIds.has(j.id))
	);

	const someOnPageSelected = $derived(
		moderatableJobs.some((j) => selectedIds.has(j.id))
	);

	function toggleRow(id: number, checked: boolean): void {
		const next = new Set(selectedIds);
		if (checked) next.add(id);
		else next.delete(id);
		selectedIds = next;
	}

	function toggleAllOnPage(checked: boolean): void {
		const next = new Set(selectedIds);
		if (checked) {
			for (const j of moderatableJobs) next.add(j.id);
		} else {
			for (const j of moderatableJobs) next.delete(j.id);
		}
		selectedIds = next;
	}

	function clearSelection(): void {
		selectedIds = new Set();
	}

	function handleEvent(evt: EnrichmentJobStatusEvent): void {
		enrichmentStore.applyEvent(evt);
	}

	function handleSelect(job: BoatEnrichmentJobDto): void {
		void enrichmentStore.loadJob(job.id);
	}

	function handleClose(): void {
		enrichmentStore.selectJob(null);
	}

	function handleFilterChange(patch: Partial<EnrichmentJobFilter>): void {
		void enrichmentStore.refresh(patch);
	}

	function handlePageChange(page: number): void {
		clearSelection();
		enrichmentStore.setPage(page);
	}

	async function runAction(action: () => Promise<BoatEnrichmentJobDto | null>): Promise<void> {
		busy = true;
		try {
			await action();
			// Detect a 403 surfaced by the store and replace the generic error
			// message with one that points at the actual cause: only Admin /
			// EnrichmentModerator roles can trigger Enrich actions.
			if (enrichmentStore.error && isPermissionDenied(enrichmentStore.error)) {
				enrichmentStore.error =
					'You do not have permission to run enrichment. Admin or EnrichmentModerator role required.';
			}
			await enrichmentStore.refresh();
		} finally {
			busy = false;
		}
	}

	function isPermissionDenied(message: string): boolean {
		const lower = message.toLowerCase();
		return (
			lower.includes('403') ||
			lower.includes('forbidden') ||
			lower.includes('not authorized') ||
			lower.includes('unauthorized')
		);
	}

	async function doBulkApprove(): Promise<void> {
		if (selectedJobs.length === 0) return;

		const skipped: BulkEnrichmentFailureDto[] = [];
		const items: Array<{ id: number; matchId: number }> = [];
		for (const job of selectedJobs) {
			if (job.selectedMatchId != null) {
				items.push({ id: job.id, matchId: job.selectedMatchId });
			} else {
				skipped.push({
					id: job.id,
					code: 'NoSelectedMatch',
					message: `Job #${job.id} has no auto-selected match — approve individually.`
				});
			}
		}

		bulkRunning = true;
		bulkBanner = null;
		bulkResult = null;

		try {
			if (items.length === 0) {
				bulkResult = {
					successCount: 0,
					failureCount: skipped.length,
					succeeded: [],
					failures: skipped
				};
				bulkBanner = `0 approved · ${skipped.length} skipped`;
				return;
			}

			const resp = await apiService.bulkApproveEnrichmentJobs(items);
			if (!resp.success || !resp.data) {
				if (resp.statusCode === 403 || (resp.error && isPermissionDenied(resp.error))) {
					bulkBanner =
						'You do not have permission to run enrichment. Admin or EnrichmentModerator role required.';
				} else {
					bulkBanner = `Bulk approve failed: ${resp.error ?? 'unknown error'}`;
				}
				logger.error('[enrichment] bulk approve failed', resp);
				return;
			}

			const merged: BulkEnrichmentResultDto = {
				successCount: resp.data.successCount,
				failureCount: resp.data.failureCount + skipped.length,
				succeeded: resp.data.succeeded,
				failures: [...resp.data.failures, ...skipped]
			};
			bulkResult = merged;
			bulkBanner =
				`${merged.successCount} approved · ${merged.failureCount} failed`;
			clearSelection();
			await enrichmentStore.refresh();
		} finally {
			bulkRunning = false;
		}
	}

	async function doBulkReject(): Promise<void> {
		if (selectedJobs.length === 0) return;
		const reason = await showPrompt({
			title: 'Reject enrichment jobs',
			message: `Reject ${selectedJobs.length} enrichment job(s). Provide a reason:`,
			inputLabel: 'Reason',
			initialValue: 'Bulk rejected by admin',
			confirmLabel: 'Reject',
			variant: 'destructive'
		});
		if (!reason || !reason.trim()) return;

		const ids = selectedJobs.map((j) => j.id);
		bulkRunning = true;
		bulkBanner = null;
		bulkResult = null;

		try {
			const resp = await apiService.bulkRejectEnrichmentJobs(ids, reason.trim());
			if (!resp.success || !resp.data) {
				if (resp.statusCode === 403 || (resp.error && isPermissionDenied(resp.error))) {
					bulkBanner =
						'You do not have permission to run enrichment. Admin or EnrichmentModerator role required.';
				} else {
					bulkBanner = `Bulk reject failed: ${resp.error ?? 'unknown error'}`;
				}
				logger.error('[enrichment] bulk reject failed', resp);
				return;
			}
			bulkResult = resp.data;
			bulkBanner =
				`${resp.data.successCount} rejected · ${resp.data.failureCount} failed`;
			clearSelection();
			await enrichmentStore.refresh();
		} finally {
			bulkRunning = false;
		}
	}

	function dismissBanner(): void {
		bulkBanner = null;
		bulkResult = null;
	}

	onMount(() => {
		void enrichmentStore.refresh();
		void enrichmentStore.loadStats();
		const conn = signalrService.scraperConnection;
		if (conn) {
			conn.on(ScraperHubMethods.EnrichmentJobStatusChanged, handleEvent);
			logger.info('[enrichment] SignalR listener attached');
		}
	});

	onDestroy(() => {
		const conn = signalrService.scraperConnection;
		if (conn) {
			conn.off(ScraperHubMethods.EnrichmentJobStatusChanged, handleEvent);
		}
	});
</script>

<div class="space-y-6 pb-28">
	{#if enrichmentStore.stats}
		<div class="grid grid-cols-3 gap-3">
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/50 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/60">Total</div>
				<div class="mt-1 text-2xl font-semibold text-cyan-50">{enrichmentStore.stats.totalJobs}</div>
			</div>
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/50 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/60">Success rate</div>
				<div class="mt-1 text-2xl font-semibold text-cyan-50">
					{(enrichmentStore.stats.successRate * 100).toFixed(1)}%
				</div>
			</div>
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/50 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/60">Dead-lettered</div>
				<div class="mt-1 text-2xl font-semibold text-cyan-50">{enrichmentStore.stats.deadLetterCount}</div>
			</div>
		</div>
	{/if}

	{#if enrichmentStore.error}
		<div
			role="alert"
			class="rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive"
		>
			{enrichmentStore.error}
		</div>
	{/if}

	{#if bulkBanner}
		<div
			role="status"
			class="flex items-start justify-between gap-4 rounded-md border border-primary/30 bg-primary/5 p-3 text-sm"
		>
			<div class="space-y-1">
				<div class="font-medium">{bulkBanner}</div>
				{#if bulkResult && bulkResult.failures.length > 0}
					<ul class="list-disc pl-5 text-xs text-muted-foreground">
						{#each bulkResult.failures as f (f.id)}
							<li>
								<span class="font-mono">#{f.id}</span> — <span class="font-semibold">{f.code}</span>: {f.message}
							</li>
						{/each}
					</ul>
				{/if}
			</div>
			<button
				type="button"
				class="text-xs text-muted-foreground hover:text-foreground"
				onclick={dismissBanner}
				aria-label="Dismiss notification">Dismiss</button
			>
		</div>
	{/if}

	<Tabs bind:value={activeTab} class="space-y-4">
		<TabsList class="grid w-full max-w-md grid-cols-2">
			<TabsTrigger value="jobs">Jobs &amp; Moderation</TabsTrigger>
			<TabsTrigger value="durations">Stage Durations</TabsTrigger>
		</TabsList>

		<TabsContent value="jobs" class="space-y-6">
	{#if moderatableJobs.length > 0}
		<section
			class="rounded-md border bg-card p-3"
			aria-label="Moderation queue bulk selection"
		>
			<div class="mb-2 flex items-center justify-between">
				<h2 class="text-sm font-semibold">
					Moderation queue ({moderatableJobs.length} on this page)
				</h2>
				<div class="text-xs text-muted-foreground">
					{selectedJobs.length} selected
				</div>
			</div>
			<table class="w-full text-sm">
				<thead class="border-b text-left text-xs uppercase">
					<tr>
						<th class="w-10 px-2 py-1">
							<input
								type="checkbox"
								aria-label="Select all on page"
								checked={allOnPageSelected}
								indeterminate={!allOnPageSelected && someOnPageSelected}
								onchange={(e) => toggleAllOnPage((e.target as HTMLInputElement).checked)}
							/>
						</th>
						<th class="px-2 py-1">ID</th>
						<th class="px-2 py-1">Subject</th>
						<th class="px-2 py-1">Matches</th>
						<th class="px-2 py-1">Selected match</th>
						<th class="px-2 py-1">Reason</th>
					</tr>
				</thead>
				<tbody>
					{#each moderatableJobs as job (job.id)}
						<tr class="border-b">
							<td class="px-2 py-1">
								<input
									type="checkbox"
									aria-label={`Select job ${job.id}`}
									checked={selectedIds.has(job.id)}
									onchange={(e) => toggleRow(job.id, (e.target as HTMLInputElement).checked)}
								/>
							</td>
							<td class="px-2 py-1 font-mono text-xs">#{job.id}</td>
							<td class="px-2 py-1 text-xs">
								{[job.make, job.model, job.year ? `(${job.year})` : null]
									.filter(Boolean)
									.join(' ') || `Listing #${job.boatListingId ?? job.boatId ?? '—'}`}
							</td>
							<td class="px-2 py-1 text-xs">{job.matchCount}</td>
							<td class="px-2 py-1 text-xs">
								{job.selectedMatchId ?? '—'}
							</td>
							<td
								class="px-2 py-1 text-xs text-muted-foreground"
								title={job.failureReason ?? ''}
							>
								{#if job.failureReason}
									<span class="font-mono">{job.failureReason}</span>
								{:else if job.matchCount > 1}
									Ambiguous match ({job.matchCount} candidates)
								{:else}
									—
								{/if}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</section>
	{/if}

	<div class="flex gap-4">
		<div class="flex-1 min-w-0">
			<EnrichmentJobsTable
				jobs={enrichmentStore.jobs}
				loading={enrichmentStore.loading}
				page={enrichmentStore.page}
				pageSize={enrichmentStore.pageSize}
				totalCount={enrichmentStore.totalCount}
				totalPages={enrichmentStore.totalPages}
				filter={enrichmentStore.filter}
				disabled={false}
				onSelect={handleSelect}
				onFilterChange={handleFilterChange}
				onPageChange={handlePageChange}
			/>
		</div>

		{#if enrichmentStore.selectedJob}
			<JobDetailPanel
				job={enrichmentStore.selectedJob}
				{busy}
				disabled={false}
				onClose={handleClose}
				onApprove={(matchId, notes) =>
					runAction(() => enrichmentStore.approve(enrichmentStore.selectedJob!.id, matchId, notes))}
				onReject={(reason) =>
					runAction(() => enrichmentStore.reject(enrichmentStore.selectedJob!.id, reason))}
				onCancel={() => runAction(() => enrichmentStore.cancel(enrichmentStore.selectedJob!.id))}
				onRetry={() => runAction(() => enrichmentStore.retry(enrichmentStore.selectedJob!.id))}
			/>
		{/if}
	</div>
		</TabsContent>

		<TabsContent value="durations" class="space-y-4">
			<StageDurationPanel disabled={false} />
		</TabsContent>
	</Tabs>
</div>

{#if selectedJobs.length > 0}
	<div
		class="fixed inset-x-0 bottom-0 z-40 border-t bg-background/95 px-6 py-3 shadow-lg backdrop-blur"
		role="region"
		aria-label="Bulk moderation actions"
	>
		<div class="mx-auto flex max-w-7xl items-center justify-between gap-4">
			<div class="text-sm">
				<span class="font-semibold">{selectedJobs.length}</span> job(s) selected
				{#if bulkRunning}
					<span class="ml-3 text-xs text-muted-foreground">working…</span>
				{/if}
			</div>
			<div class="flex gap-2">
				<Button variant="ghost" size="sm" onclick={clearSelection} disabled={bulkRunning}>
					Clear
				</Button>
				<Button
					variant="destructive"
					size="sm"
					onclick={doBulkReject}
					disabled={bulkRunning}
				>
					Reject selected ({selectedJobs.length})
				</Button>
				<Button size="sm" onclick={doBulkApprove} disabled={bulkRunning}>
					Approve selected ({selectedJobs.length})
				</Button>
			</div>
		</div>
	</div>
{/if}
