<script lang="ts">
	import { Play, ChevronDown } from '@lucide/svelte';
	import { type SystemRecurringJobDto, formatDate, formatRelativeTime } from './jobUtils';
	import { DataTable, type DataTableColumn } from '$lib/components/admin/shell';

	interface Props {
		jobs: SystemRecurringJobDto[];
		expandedJobId: string | null;
		onExpand: (id: string) => void;
		/** Omitted for a viewer who may not change jobs (Moderator, S17) — the button is hidden. */
		onTrigger?: (id: string) => void;
	}

	let { jobs, expandedJobId, onExpand, onTrigger }: Props = $props();

	const columns: DataTableColumn<SystemRecurringJobDto>[] = [
		{ key: 'id', header: 'Job ID', priority: 'lg' },
		{ key: 'method', header: 'Method', priority: 'always' },
		{ key: 'cron', header: 'Schedule', priority: 'md' },
		{
			key: 'last',
			header: 'Last run',
			priority: 'sm',
			accessor: (j) => formatRelativeTime(j.lastExecution)
		},
		{
			key: 'next',
			header: 'Next run',
			priority: 'lg',
			accessor: (j) => formatDate(j.nextExecution)
		}
	];
</script>

<DataTable
	label="Recurring jobs"
	rows={jobs}
	{columns}
	rowId={(j) => j.id}
	emptyTitle="No recurring jobs configured"
	emptyDescription="Hangfire recurring jobs registered at startup will show here."
>
	{#snippet cell(job, col)}
		{#if col.key === 'id'}
			<span class="font-mono text-xs text-cyan-300/80">{job.id}</span>
		{:else if col.key === 'method'}
			<span class="text-sm text-cyan-100">{job.method}</span>
		{:else if col.key === 'cron'}
			<span class="font-mono text-xs text-cyan-200">{job.cronExpression}</span>
		{:else if col.key === 'last'}
			<span class="text-xs text-cyan-300/80">{formatRelativeTime(job.lastExecution)}</span>
		{:else if col.key === 'next'}
			<span class="text-xs text-cyan-300/80">{formatDate(job.nextExecution)}</span>
		{/if}
	{/snippet}

	{#snippet rowActions(job)}
		<div class="flex items-center justify-end gap-1">
			{#if onTrigger}
				<button
					type="button"
					onclick={() => onTrigger(job.id)}
					class="rounded p-1.5 text-cyan-300 transition-colors hover:bg-cyan-400/10"
					title="Run now"
					aria-label="Run now"
				>
					<Play class="h-4 w-4" />
				</button>
			{/if}
			<button
				type="button"
				onclick={() => onExpand(job.id)}
				class="rounded p-1.5 text-cyan-300 transition-colors hover:bg-cyan-400/10"
				title="Toggle details"
				aria-label="Toggle details"
				aria-expanded={expandedJobId === job.id}
			>
				<ChevronDown
					class="h-4 w-4 transition-transform {expandedJobId === job.id ? 'rotate-180' : ''}"
				/>
			</button>
		</div>
		{#if expandedJobId === job.id}
			<div class="mt-2 w-full rounded-md border border-cyan-400/15 bg-slate-900/60 p-3 text-xs">
				<div class="mb-1.5 grid grid-cols-2 gap-2">
					<div>
						<span class="text-cyan-300/70">Timezone: </span>
						<span class="text-cyan-200">{job.timeZone || 'UTC'}</span>
					</div>
					<div>
						<span class="text-cyan-300/70">Queue: </span>
						<span class="text-cyan-200">{job.queue || 'default'}</span>
					</div>
				</div>
				<div class="grid grid-cols-3 gap-2">
					<div>
						<span class="text-cyan-300/70">Total: </span>
						<span class="text-cyan-200">{job.totalExecutions}</span>
					</div>
					<div>
						<span class="text-cyan-300/70">Succeeded: </span>
						<span class="text-emerald-300">{job.successfulExecutions}</span>
					</div>
					<div>
						<span class="text-cyan-300/70">Failed: </span>
						<span class="text-rose-300">{job.failedExecutions}</span>
					</div>
				</div>
			</div>
		{/if}
	{/snippet}

	{#snippet mobileCard(job)}
		<div class="flex min-w-0 flex-col gap-1.5">
			<div class="min-w-0">
				<div class="truncate text-sm font-medium text-cyan-100">{job.method}</div>
				<div class="truncate font-mono text-[11px] text-cyan-300/60">{job.id}</div>
			</div>
			<div class="font-mono text-xs text-cyan-200">{job.cronExpression}</div>
			<div class="flex items-center justify-between text-[11px] text-cyan-300/60">
				<span>Last: {formatRelativeTime(job.lastExecution)}</span>
				<span>Next: {formatRelativeTime(job.nextExecution)}</span>
			</div>
		</div>
	{/snippet}
</DataTable>
