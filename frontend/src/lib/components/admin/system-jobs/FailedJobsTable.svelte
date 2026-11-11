<script lang="ts">
	import { RotateCcw, Trash2, ChevronDown } from '@lucide/svelte';
	import { type SystemJobDto, formatDate } from './jobUtils';
	import { DataTable, type DataTableColumn } from '$lib/components/admin/shell';

	interface Props {
		jobs: SystemJobDto[];
		expandedJobId: string | null;
		onExpand: (id: string) => void;
		/** Omitted for a viewer who may not change jobs (Moderator, S17) — the button is hidden. */
		onRetry?: (id: string) => void;
		onDelete?: (id: string) => void;
	}

	let { jobs, expandedJobId, onExpand, onRetry, onDelete }: Props = $props();

	const columns: DataTableColumn<SystemJobDto>[] = [
		{ key: 'jobId', header: 'Job ID', priority: 'md' },
		{ key: 'method', header: 'Method', priority: 'always' },
		{ key: 'exception', header: 'Exception', priority: 'sm' },
		{ key: 'retries', header: 'Retries', priority: 'md', align: 'right' }
	];
</script>

<DataTable
	label="Failed jobs"
	rows={jobs}
	{columns}
	rowId={(j) => j.jobId}
	emptyTitle="No failed jobs"
	emptyDescription="Failed Hangfire jobs will appear here once they occur."
>
	{#snippet cell(job, col)}
		{#if col.key === 'jobId'}
			<span class="font-mono text-xs text-cyan-300/80">{job.jobId}</span>
		{:else if col.key === 'method'}
			<span class="text-sm text-cyan-100">{job.method}</span>
		{:else if col.key === 'exception'}
			<span class="text-xs text-rose-300">{job.exceptionType}</span>
		{:else if col.key === 'retries'}
			<span class="font-mono text-xs text-amber-300">{job.failureCount}</span>
		{/if}
	{/snippet}

	{#snippet rowActions(job)}
		<div class="flex items-center justify-end gap-1">
			{#if onRetry}
				<button
					type="button"
					onclick={() => onRetry(job.jobId)}
					class="rounded p-1.5 text-amber-300 transition-colors hover:bg-amber-400/10"
					title="Retry job"
					aria-label="Retry job"
				>
					<RotateCcw class="h-4 w-4" />
				</button>
			{/if}
			{#if onDelete}
				<button
					type="button"
					onclick={() => onDelete(job.jobId)}
					class="rounded p-1.5 text-rose-300 transition-colors hover:bg-rose-400/10"
					title="Delete job"
					aria-label="Delete job"
				>
					<Trash2 class="h-4 w-4" />
				</button>
			{/if}
			<button
				type="button"
				onclick={() => onExpand(job.jobId)}
				class="rounded p-1.5 text-cyan-300 transition-colors hover:bg-cyan-400/10"
				title="Toggle details"
				aria-label="Toggle details"
				aria-expanded={expandedJobId === job.jobId}
			>
				<ChevronDown
					class="h-4 w-4 transition-transform {expandedJobId === job.jobId ? 'rotate-180' : ''}"
				/>
			</button>
		</div>
		{#if expandedJobId === job.jobId}
			<div class="mt-2 w-full rounded-md border border-rose-500/30 bg-rose-500/5 p-3 text-xs">
				<div class="mb-1.5">
					<span class="font-medium text-cyan-300/70">Message: </span>
					<span class="break-words font-mono text-rose-200">{job.exceptionMessage}</span>
				</div>
				{#if job.completedAt}
					<div>
						<span class="font-medium text-cyan-300/70">Failed at: </span>
						<span class="text-cyan-200">{formatDate(job.completedAt)}</span>
					</div>
				{/if}
			</div>
		{/if}
	{/snippet}

	{#snippet mobileCard(job)}
		<div class="flex min-w-0 flex-col gap-1.5">
			<div class="flex items-start justify-between gap-2">
				<div class="min-w-0">
					<div class="truncate text-sm font-medium text-cyan-100">{job.method}</div>
					<div class="truncate font-mono text-[11px] text-cyan-300/60">{job.jobId}</div>
				</div>
				<span class="flex-shrink-0 font-mono text-xs text-amber-300">×{job.failureCount}</span>
			</div>
			<div class="truncate text-xs text-rose-300" title={job.exceptionMessage}>
				{job.exceptionType}
			</div>
		</div>
	{/snippet}
</DataTable>
