<script lang="ts">
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import {
		EnrichmentScope,
		EnrichmentScopeLabel,
		EnrichmentStage,
		EnrichmentStageLabel,
		EnrichmentPriority,
		EnrichmentPriorityLabel,
		type DlqJobDto,
		type PagedResult
	} from '$lib/types/enrichment';
	import { Button } from '$lib/components/ui/button';
	import { logger } from '$lib/utils/logger';
	import { RotateCw, AlertTriangle, RefreshCw, ExternalLink } from '@lucide/svelte';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';

	let page = $state(1);
	let pageSize = $state(25);
	let result = $state<PagedResult<DlqJobDto> | null>(null);
	let loading = $state(false);
	let error = $state<string | null>(null);
	let replayingId = $state<number | null>(null);
	let banner = $state<{ kind: 'ok' | 'err'; text: string } | null>(null);

	async function load(): Promise<void> {
		loading = true;
		error = null;
		try {
			// apiService.getEnrichmentDlq returns apiService's local PagedResult<T>
			// (no `hasMore`); this page's PagedResult mirror requires it. The two
			// PagedResult definitions are a separate pre-existing drift — bridge the
			// shape here (the DlqJobDto element type is now canonical, runtime payload
			// identical).
			result = (await apiService.getEnrichmentDlq(page, pageSize)) as unknown as PagedResult<DlqJobDto>;
		} catch (e) {
			const msg = e instanceof Error ? e.message : String(e);
			error = `Failed to load DLQ: ${msg}`;
			logger.error('[enrichment-dlq] load failed', e);
		} finally {
			loading = false;
		}
	}

	async function replay(jobId: number): Promise<void> {
		if (replayingId !== null) return;
		const confirmed = await showConfirm({
			title: `Replay job #${jobId}?`,
			message: 'It will be re-queued with a fresh attempt counter.',
			confirmLabel: 'Replay'
		});
		if (!confirmed) return;

		replayingId = jobId;
		banner = null;
		try {
			const resp = await apiService.replayEnrichmentDlqJob(jobId);
			if (!resp.success || !resp.data) {
				banner = {
					kind: 'err',
					text: `Replay failed: ${resp.errorDetails?.message ?? resp.error ?? 'unknown error'}`
				};
				return;
			}
			banner = { kind: 'ok', text: resp.data.message };
			await load();
		} finally {
			replayingId = null;
		}
	}

	function pageChange(next: number): void {
		if (next < 1) return;
		if (result && next > (result.totalPages ?? 1)) return;
		page = next;
		void load();
	}

	const items = $derived(result?.items ?? []);
	const totalCount = $derived(result?.totalCount ?? 0);
	const totalPages = $derived(result?.totalPages ?? 1);
	const currentPage = $derived(result?.page ?? 1);

	function subjectLabel(j: DlqJobDto): string {
		const parts = [j.make, j.model, j.year ? `(${j.year})` : null]
			.filter(Boolean)
			.join(' ');
		if (parts) return parts;
		if (j.boatListingId) return `Listing #${j.boatListingId}`;
		if (j.boatId) return `Boat #${j.boatId}`;
		return `Job #${j.id}`;
	}

	function fmtUtc(s: string | undefined): string {
		if (!s) return '—';
		try {
			return new Date(s).toLocaleString();
		} catch {
			return s;
		}
	}

	onMount(() => {
		void load();
	});
</script>

<div class="space-y-4">
	<div class="flex items-center justify-between gap-3">
		<div class="flex items-center gap-2">
			<AlertTriangle class="h-5 w-5 text-amber-400" />
			<h2 class="text-lg font-semibold text-cyan-50">Dead-letter queue</h2>
			{#if result}
				<span class="text-xs text-cyan-300/60">
					({totalCount} total)
				</span>
			{/if}
		</div>
		<Button size="sm" variant="outline" onclick={() => void load()} disabled={loading}>
			<RefreshCw class="mr-2 h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</Button>
	</div>

	<p class="text-sm text-cyan-300/70">
		Enrichment jobs that exhausted their retry budget. Replay re-queues a single job
		with attempt counter reset; use it after the underlying cause has been fixed
		(e.g., LLM outage, scraper config bug). For non-retryable failures see the main
		Jobs tab and use Retry.
	</p>

	{#if banner}
		<div
			role={banner.kind === 'ok' ? 'status' : 'alert'}
			class="rounded-md border p-3 text-sm {banner.kind === 'ok'
				? 'border-emerald-400/30 bg-emerald-400/10 text-emerald-100'
				: 'border-destructive/40 bg-destructive/10 text-destructive'}"
		>
			{banner.text}
		</div>
	{/if}

	{#if error}
		<div
			role="alert"
			class="rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive"
		>
			{error}
		</div>
	{/if}

	<div class="overflow-x-auto rounded-lg border border-cyan-400/15 bg-slate-900/40">
		<table class="w-full text-sm">
			<thead class="border-b border-cyan-400/10 text-left text-xs uppercase tracking-wide text-cyan-300/60">
				<tr>
					<th class="px-3 py-2">Job</th>
					<th class="px-3 py-2">Scope</th>
					<th class="px-3 py-2">Subject</th>
					<th class="px-3 py-2">Stage</th>
					<th class="px-3 py-2">Priority</th>
					<th class="px-3 py-2">Attempts</th>
					<th class="px-3 py-2">Failed at</th>
					<th class="px-3 py-2">Reason</th>
					<th class="px-3 py-2 text-right">Actions</th>
				</tr>
			</thead>
			<tbody>
				{#if loading && !result}
					<tr><td colspan="9" class="px-3 py-6 text-center text-cyan-300/60">Loading…</td></tr>
				{:else if result && items.length === 0}
					<tr>
						<td colspan="9" class="px-3 py-6 text-center text-cyan-300/60">
							No dead-lettered jobs — the queue is empty.
						</td>
					</tr>
				{:else if result}
					{#each items as job (job.id)}
						<tr class="border-b border-cyan-400/10 last:border-b-0 hover:bg-cyan-400/[0.02]">
							<td class="px-3 py-2 font-mono text-xs">
								<a
									href={`/admin/enrichment?jobId=${job.id}`}
									class="inline-flex items-center gap-1 text-cyan-200 hover:text-cyan-100"
								>
									#{job.id}
									<ExternalLink class="h-3 w-3" />
								</a>
							</td>
							<td class="px-3 py-2 text-xs">
								{EnrichmentScopeLabel[job.scope as EnrichmentScope] ?? job.scope}
							</td>
							<td class="px-3 py-2 text-xs">{subjectLabel(job)}</td>
							<td class="px-3 py-2 text-xs">
								{job.currentStage != null
									? EnrichmentStageLabel[job.currentStage as EnrichmentStage]
									: '—'}
							</td>
							<td class="px-3 py-2 text-xs">
								{EnrichmentPriorityLabel[job.priority as EnrichmentPriority] ?? job.priority}
							</td>
							<td class="px-3 py-2 text-xs">
								{job.attemptCount}/{job.maxAttempts}
							</td>
							<td class="px-3 py-2 text-xs text-cyan-300/70">
								{fmtUtc(job.completedUtc ?? job.createdUtc)}
							</td>
							<td
								class="max-w-[24rem] truncate px-3 py-2 text-xs text-cyan-300/80"
								title={job.failureReason ?? ''}
							>
								{job.failureReason ?? '—'}
							</td>
							<td class="px-3 py-2 text-right">
								<Button
									size="sm"
									variant="outline"
									disabled={replayingId !== null}
									onclick={() => void replay(job.id)}
								>
									<RotateCw class="mr-1 h-3 w-3 {replayingId === job.id ? 'animate-spin' : ''}" />
									Replay
								</Button>
							</td>
						</tr>
					{/each}
				{/if}
			</tbody>
		</table>
	</div>

	{#if result && totalPages > 1}
		<div class="flex items-center justify-between text-xs text-cyan-300/70">
			<div>
				Page {currentPage} of {totalPages}
			</div>
			<div class="flex gap-2">
				<Button
					size="sm"
					variant="ghost"
					disabled={currentPage <= 1 || loading}
					onclick={() => pageChange(currentPage - 1)}
				>
					Previous
				</Button>
				<Button
					size="sm"
					variant="ghost"
					disabled={currentPage >= totalPages || loading}
					onclick={() => pageChange(currentPage + 1)}
				>
					Next
				</Button>
			</div>
		</div>
	{/if}
</div>
