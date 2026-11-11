<script lang="ts">
	import { DataTable, type DataTableColumn } from '$lib/components/admin/shell';
	import {
		LogIn,
		Plus,
		Pencil,
		Trash2,
		Play,
		Square,
		AlertTriangle,
		Activity
	} from '@lucide/svelte';
	import type { Component } from 'svelte';

	interface AuditLog {
		id: string;
		action: string;
		userEmail: string;
		userId: string;
		entityType: string;
		entityId: string;
		details: string;
		ipAddress: string;
		timestamp: string;
	}

	interface Pagination {
		page: number;
		pageSize: number;
		totalCount: number;
		totalPages: number;
	}

	interface Props {
		auditLogs: AuditLog[];
		pagination: Pagination;
		onPageChange: (page: number) => void | Promise<void>;
	}

	let { auditLogs, pagination, onPageChange }: Props = $props();

	function getActionIcon(action: string): Component {
		if (action.includes('Login')) return LogIn as unknown as Component;
		if (action.includes('Create')) return Plus as unknown as Component;
		if (action.includes('Update')) return Pencil as unknown as Component;
		if (action.includes('Delete')) return Trash2 as unknown as Component;
		if (action.includes('Start')) return Play as unknown as Component;
		if (action.includes('Stop')) return Square as unknown as Component;
		if (action.includes('Failed')) return AlertTriangle as unknown as Component;
		return Activity as unknown as Component;
	}

	function getActionColor(action: string): string {
		if (action.includes('Failed') || action.includes('Delete'))
			return 'border-rose-400/40 bg-rose-400/10 text-rose-200';
		if (action.includes('Create') || action.includes('Start'))
			return 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200';
		if (action.includes('Update') || action.includes('Stop'))
			return 'border-amber-400/40 bg-amber-400/10 text-amber-200';
		if (action.includes('Login'))
			return 'border-cyan-400/40 bg-cyan-400/10 text-cyan-200';
		return 'border-violet-400/40 bg-violet-400/10 text-violet-200';
	}

	function formatRelativeTime(timestamp: string): string {
		const date = new Date(timestamp);
		const now = new Date();
		const diffInMinutes = Math.floor((now.getTime() - date.getTime()) / (1000 * 60));
		if (diffInMinutes < 1) return 'just now';
		if (diffInMinutes < 60) return `${diffInMinutes}m ago`;
		if (diffInMinutes < 1440) return `${Math.floor(diffInMinutes / 60)}h ago`;
		return `${Math.floor(diffInMinutes / 1440)}d ago`;
	}

	function truncate(text: string | null | undefined, maxLength = 80): string {
		if (!text) return '—';
		return text.length <= maxLength ? text : text.substring(0, maxLength) + '…';
	}

	const columns: DataTableColumn<AuditLog>[] = [
		{ key: 'action', header: 'Action', priority: 'always' },
		{ key: 'user', header: 'User', priority: 'sm', accessor: (l) => l.userEmail || 'Anonymous' },
		{ key: 'entity', header: 'Entity', priority: 'md' },
		{ key: 'details', header: 'Details', priority: 'lg' },
		{ key: 'ip', header: 'IP', priority: 'xl', accessor: (l) => l.ipAddress || '—' },
		{
			key: 'time',
			header: 'When',
			priority: 'sm',
			accessor: (l) => formatRelativeTime(l.timestamp)
		}
	];
</script>

<DataTable
	label="Audit logs"
	rows={auditLogs}
	{columns}
	rowId={(l) => l.id}
	emptyTitle="No audit entries match the current filters"
	emptyDescription="Widen the date range or clear filters to see results."
>
	{#snippet cell(log, col)}
		{#if col.key === 'action'}
			{@const Icon = getActionIcon(log.action)}
			<div class="flex items-center gap-2.5">
				<span
					class="inline-flex h-7 w-7 flex-shrink-0 items-center justify-center rounded-md border {getActionColor(
						log.action
					)}"
				>
					<Icon class="h-3.5 w-3.5" />
				</span>
				<div class="min-w-0">
					<div class="truncate text-sm font-medium text-cyan-100">{log.action}</div>
					{#if log.entityType}
						<div class="truncate text-[11px] text-cyan-300/60">{log.entityType}</div>
					{/if}
				</div>
			</div>
		{:else if col.key === 'user'}
			<div class="min-w-0">
				<div class="truncate text-sm text-cyan-100">{log.userEmail || 'Anonymous'}</div>
				{#if log.userId}
					<div class="truncate font-mono text-[11px] text-cyan-300/60">{log.userId}</div>
				{/if}
			</div>
		{:else if col.key === 'entity'}
			<span
				class="inline-block max-w-[12rem] truncate rounded border border-cyan-400/15 bg-cyan-400/5 px-1.5 py-0.5 font-mono text-[11px] text-cyan-200"
			>
				{log.entityId || '—'}
			</span>
		{:else if col.key === 'details'}
			<span class="block max-w-md truncate text-xs text-cyan-200/80" title={log.details}>
				{truncate(log.details)}
			</span>
		{:else if col.key === 'ip'}
			<span class="font-mono text-xs text-cyan-300/80">{log.ipAddress || '—'}</span>
		{:else if col.key === 'time'}
			<div class="text-xs">
				<div class="text-cyan-200">{formatRelativeTime(log.timestamp)}</div>
				<div class="text-[11px] text-cyan-300/60">
					{new Date(log.timestamp).toLocaleString()}
				</div>
			</div>
		{/if}
	{/snippet}

	{#snippet mobileCard(log)}
		{@const Icon = getActionIcon(log.action)}
		<div class="flex min-w-0 flex-col gap-1.5">
			<div class="flex items-start justify-between gap-2">
				<div class="flex min-w-0 items-center gap-2">
					<span
						class="inline-flex h-7 w-7 flex-shrink-0 items-center justify-center rounded-md border {getActionColor(
							log.action
						)}"
					>
						<Icon class="h-3.5 w-3.5" />
					</span>
					<div class="min-w-0">
						<div class="truncate text-sm font-medium text-cyan-100">{log.action}</div>
						{#if log.entityType}
							<div class="truncate text-[11px] text-cyan-300/60">{log.entityType}</div>
						{/if}
					</div>
				</div>
				<span class="flex-shrink-0 text-[11px] text-cyan-300/60">
					{formatRelativeTime(log.timestamp)}
				</span>
			</div>
			<div class="truncate text-xs text-cyan-200/80">{log.userEmail || 'Anonymous'}</div>
			{#if log.details}
				<div class="line-clamp-2 text-[11px] text-cyan-300/70" title={log.details}>
					{log.details}
				</div>
			{/if}
			<div class="flex items-center justify-between text-[11px] text-cyan-300/60">
				{#if log.entityId}
					<span class="truncate font-mono">{log.entityId}</span>
				{/if}
				{#if log.ipAddress}
					<span class="font-mono">{log.ipAddress}</span>
				{/if}
			</div>
		</div>
	{/snippet}

	{#snippet footer()}
		{#if pagination.totalPages > 1}
			<div
				class="flex flex-col gap-3 px-2 sm:flex-row sm:items-center sm:justify-between"
			>
				<div class="text-xs text-cyan-300/70">
					Showing {(pagination.page - 1) * pagination.pageSize + 1}–{Math.min(
						pagination.page * pagination.pageSize,
						pagination.totalCount
					)} of {pagination.totalCount}
				</div>
				<div class="flex items-center gap-1.5">
					<button
						type="button"
						onclick={() => onPageChange(pagination.page - 1)}
						disabled={pagination.page <= 1}
						class="inline-flex items-center gap-1 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/15 disabled:opacity-40"
					>
						Prev
					</button>
					{#each Array.from({ length: Math.min(5, pagination.totalPages) }, (_, i) => Math.max(1, pagination.page - 2) + i) as pageNum (pageNum)}
						{#if pageNum <= pagination.totalPages}
							<button
								type="button"
								onclick={() => onPageChange(pageNum)}
								class="inline-flex h-7 min-w-7 items-center justify-center rounded-md border px-2 text-xs font-medium transition-colors
								{pageNum === pagination.page
									? 'border-cyan-400 bg-cyan-400/20 text-cyan-50'
									: 'border-cyan-400/30 bg-cyan-400/5 text-cyan-100 hover:bg-cyan-400/15'}"
							>
								{pageNum}
							</button>
						{/if}
					{/each}
					<button
						type="button"
						onclick={() => onPageChange(pagination.page + 1)}
						disabled={pagination.page >= pagination.totalPages}
						class="inline-flex items-center gap-1 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/15 disabled:opacity-40"
					>
						Next
					</button>
				</div>
			</div>
		{/if}
	{/snippet}
</DataTable>
