<script lang="ts">
	import {
		Play,
		RotateCcw,
		Trash2,
		AlertTriangle,
		CheckCircle,
		Hourglass,
		Zap,
		ChevronDown
	} from '@lucide/svelte';
	import {
		type SystemJobDto,
		isFailedStatus,
		getStatusColor,
		getStatusBg,
		formatDate,
		formatRelativeTime
	} from './jobUtils';
	import { DataTable, type DataTableColumn } from '$lib/components/admin/shell';

	interface Props {
		jobs: SystemJobDto[];
		expandedJobId: string | null;
		onExpand: (id: string) => void;
		/** Omitted for a viewer who may not change jobs (Moderator, S17) — the button is hidden. */
		onTrigger?: (id: string) => void;
		onRetry?: (id: string) => void;
		onDelete?: (id: string) => void;
	}

	let { jobs, expandedJobId, onExpand, onTrigger, onRetry, onDelete }: Props = $props();

	const columns: DataTableColumn<SystemJobDto>[] = [
		{ key: 'jobId', header: 'Job ID', priority: 'sm' },
		{ key: 'method', header: 'Method', priority: 'always' },
		{ key: 'status', header: 'Status', priority: 'always' },
		{
			key: 'created',
			header: 'Created',
			priority: 'md',
			accessor: (j) => formatRelativeTime(j.createdAt)
		}
	];
</script>

<DataTable
	label="Jobs"
	rows={jobs}
	{columns}
	rowId={(j) => j.jobId}
	emptyTitle="No jobs to show"
	emptyDescription="Recent Hangfire jobs will appear here once they run."
>
	{#snippet cell(job, col)}
		{#if col.key === 'jobId'}
			<span class="font-mono text-xs text-cyan-300/80">{job.jobId}</span>
		{:else if col.key === 'method'}
			<span class="text-sm text-cyan-100">{job.method}</span>
		{:else if col.key === 'status'}
			<span
				class="inline-flex items-center gap-1.5 rounded-full border px-2 py-0.5 text-xs font-medium {getStatusBg(
					job.status
				)} {getStatusColor(job.status)}"
			>
				{#if job.status === 'Succeeded'}
					<CheckCircle class="h-3 w-3" />
				{:else if job.status === 'Failed'}
					<AlertTriangle class="h-3 w-3" />
				{:else if job.status === 'Processing'}
					<Zap class="h-3 w-3" />
				{:else}
					<Hourglass class="h-3 w-3" />
				{/if}
				{job.status}
			</span>
		{:else if col.key === 'created'}
			<span class="text-xs text-cyan-300/80">{formatRelativeTime(job.createdAt)}</span>
		{/if}
	{/snippet}

	{#snippet rowActions(job)}
		<div class="flex items-center justify-end gap-1">
			{#if onTrigger}
				<button
					type="button"
					onclick={() => onTrigger(job.jobId)}
					class="rounded p-1.5 text-cyan-300 transition-colors hover:bg-cyan-400/10"
					title="Trigger job"
					aria-label="Trigger job"
				>
					<Play class="h-4 w-4" />
				</button>
			{/if}
			{#if onRetry && isFailedStatus(job.status)}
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
			<div class="mt-2 w-full rounded-md border border-cyan-400/15 bg-slate-900/60 p-3 text-xs">
				{#if job.exceptionMessage}
					<div class="mb-1.5">
						<span class="font-medium text-cyan-300/70">Error: </span>
						<span class="font-mono text-rose-300">{job.exceptionMessage}</span>
					</div>
				{/if}
				{#if job.scheduledFor}
					<div class="mb-1.5">
						<span class="font-medium text-cyan-300/70">Scheduled: </span>
						<span class="text-cyan-200">{formatDate(job.scheduledFor)}</span>
					</div>
				{/if}
				{#if job.completedAt}
					<div class="mb-1.5">
						<span class="font-medium text-cyan-300/70">Completed: </span>
						<span class="text-cyan-200">{formatDate(job.completedAt)}</span>
					</div>
				{/if}
				{#if job.failureCount > 0}
					<div>
						<span class="font-medium text-cyan-300/70">Failures: </span>
						<span class="text-amber-300">{job.failureCount}</span>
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
				<span
					class="inline-flex flex-shrink-0 items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] font-medium {getStatusBg(
						job.status
					)} {getStatusColor(job.status)}"
				>
					{job.status}
				</span>
			</div>
			<div class="text-[11px] text-cyan-300/60">
				Created {formatRelativeTime(job.createdAt)}
			</div>
		</div>
	{/snippet}
</DataTable>
