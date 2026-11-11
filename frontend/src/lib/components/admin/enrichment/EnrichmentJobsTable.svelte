<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import { formatDate } from '$lib/utils/dateUtils';
	import {
		EnrichmentPriority,
		EnrichmentPriorityLabel,
		EnrichmentScope,
		EnrichmentScopeLabel,
		EnrichmentStageLabel,
		EnrichmentStatus,
		EnrichmentStatusLabel,
		ModerationStatus,
		type BoatEnrichmentJobDto,
		type EnrichmentJobFilter
	} from '$lib/types/enrichment';

	interface Props {
		jobs: BoatEnrichmentJobDto[];
		loading: boolean;
		page: number;
		pageSize: number;
		totalCount: number;
		totalPages: number;
		filter: EnrichmentJobFilter;
		disabled?: boolean;
		onSelect: (job: BoatEnrichmentJobDto) => void;
		onFilterChange: (patch: Partial<EnrichmentJobFilter>) => void;
		onPageChange: (page: number) => void;
	}

	let {
		jobs,
		loading,
		page,
		pageSize,
		totalCount,
		totalPages,
		filter,
		disabled = false,
		onSelect,
		onFilterChange,
		onPageChange
	}: Props = $props();

	const scopeOptions = Object.values(EnrichmentScope);
	const statusOptions = Object.values(EnrichmentStatus);

	function statusVariant(status: EnrichmentStatus): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status) {
			case EnrichmentStatus.Completed:
				return 'default';
			case EnrichmentStatus.Failed:
			case EnrichmentStatus.DeadLettered:
				return 'destructive';
			case EnrichmentStatus.Running:
			case EnrichmentStatus.AwaitingCallback:
			case EnrichmentStatus.Queued:
				return 'secondary';
			case EnrichmentStatus.AwaitingModeration:
				return 'outline';
			default:
				return 'secondary';
		}
	}

	function priorityVariant(
		priority: EnrichmentPriority
	): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (priority) {
			case EnrichmentPriority.Critical:
				return 'destructive';
			case EnrichmentPriority.High:
				return 'default';
			case EnrichmentPriority.Low:
				return 'outline';
			default:
				return 'secondary';
		}
	}

	function subjectLabel(job: BoatEnrichmentJobDto): string {
		if (job.make || job.model) {
			return [job.make, job.model, job.year ? `(${job.year})` : null].filter(Boolean).join(' ');
		}
		if (job.boatListingId !== undefined) return `Listing #${job.boatListingId}`;
		if (job.boatId !== undefined) return `Boat #${job.boatId}`;
		return '—';
	}

	function handleScopeChange(e: Event) {
		const v = (e.target as HTMLSelectElement).value;
		onFilterChange({ scope: v === '' ? undefined : (v as EnrichmentScope), page: 1 });
	}

	function handleStatusChange(e: Event) {
		const v = (e.target as HTMLSelectElement).value;
		onFilterChange({ status: v === '' ? undefined : (v as EnrichmentStatus), page: 1 });
	}

	function handlePageSize(e: Event) {
		const v = Number((e.target as HTMLSelectElement).value);
		onFilterChange({ pageSize: v, page: 1 });
	}

	function handleFrom(e: Event) {
		const v = (e.target as HTMLInputElement).value;
		onFilterChange({ from: v || undefined, page: 1 });
	}

	function handleTo(e: Event) {
		const v = (e.target as HTMLInputElement).value;
		onFilterChange({ to: v || undefined, page: 1 });
	}
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-end gap-3 rounded-md border bg-card p-3">
		<label class="flex flex-col text-xs">
			<span class="mb-1 font-medium">Scope</span>
			<select
				class="h-9 rounded border bg-background px-2"
				value={filter.scope ?? ''}
				onchange={handleScopeChange}
				{disabled}
			>
				<option value="">All</option>
				{#each scopeOptions as s (s)}
					<option value={s}>{EnrichmentScopeLabel[s]}</option>
				{/each}
			</select>
		</label>

		<label class="flex flex-col text-xs">
			<span class="mb-1 font-medium">Status</span>
			<select
				class="h-9 rounded border bg-background px-2"
				value={filter.status ?? ''}
				onchange={handleStatusChange}
				{disabled}
			>
				<option value="">All</option>
				{#each statusOptions as s (s)}
					<option value={s}>{EnrichmentStatusLabel[s]}</option>
				{/each}
			</select>
		</label>

		<label class="flex flex-col text-xs">
			<span class="mb-1 font-medium">From</span>
			<input
				type="date"
				class="h-9 rounded border bg-background px-2"
				value={filter.from ?? ''}
				onchange={handleFrom}
				{disabled}
			/>
		</label>

		<label class="flex flex-col text-xs">
			<span class="mb-1 font-medium">To</span>
			<input
				type="date"
				class="h-9 rounded border bg-background px-2"
				value={filter.to ?? ''}
				onchange={handleTo}
				{disabled}
			/>
		</label>

		<label class="ml-auto flex flex-col text-xs">
			<span class="mb-1 font-medium">Page size</span>
			<select
				class="h-9 rounded border bg-background px-2"
				value={pageSize}
				onchange={handlePageSize}
				{disabled}
			>
				{#each [10, 25, 50, 100] as n (n)}
					<option value={n}>{n}</option>
				{/each}
			</select>
		</label>
	</div>

	<div class="rounded-md border">
		<table class="w-full text-sm">
			<thead class="border-b bg-muted/40 text-left text-xs uppercase">
				<tr>
					<th class="px-3 py-2">ID</th>
					<th class="px-3 py-2">Scope</th>
					<th class="px-3 py-2">Subject</th>
					<th class="px-3 py-2">Status</th>
					<th class="px-3 py-2">Priority</th>
					<th class="px-3 py-2">Stage</th>
					<th class="px-3 py-2">Attempts</th>
					<th class="px-3 py-2">Created</th>
					<th class="px-3 py-2 text-right">Actions</th>
				</tr>
			</thead>
			<tbody>
				{#if loading}
					<tr>
						<td colspan="9" class="px-3 py-6 text-center text-muted-foreground">
							Loading enrichment jobs…
						</td>
					</tr>
				{:else if jobs.length === 0}
					<tr>
						<td colspan="9" class="px-3 py-6 text-center text-muted-foreground">
							No enrichment jobs match the current filters.
						</td>
					</tr>
				{:else}
					{#each jobs as job (job.id)}
						<tr
							class="cursor-pointer border-b hover:bg-muted/30"
							onclick={() => onSelect(job)}
							onkeydown={(e) => {
								if (e.key === 'Enter' || e.key === ' ') {
									e.preventDefault();
									onSelect(job);
								}
							}}
							tabindex="0"
							role="button"
							aria-label={`Open enrichment job ${job.id}`}
						>
							<td class="px-3 py-2 font-mono text-xs">#{job.id}</td>
							<td class="px-3 py-2">{EnrichmentScopeLabel[job.scope]}</td>
							<td class="px-3 py-2">{subjectLabel(job)}</td>
							<td class="px-3 py-2">
								<Badge variant={statusVariant(job.status)}>
									{EnrichmentStatusLabel[job.status]}
								</Badge>
								{#if job.moderation === ModerationStatus.Pending && job.status === EnrichmentStatus.AwaitingModeration}
									<Badge variant="outline" class="ml-1">Needs review</Badge>
								{/if}
							</td>
							<td class="px-3 py-2">
								<Badge variant={priorityVariant(job.priority)}>
									{EnrichmentPriorityLabel[job.priority]}
								</Badge>
							</td>
							<td class="px-3 py-2 text-xs">
								{job.currentStage !== undefined ? EnrichmentStageLabel[job.currentStage] : '—'}
							</td>
							<td class="px-3 py-2 text-xs">
								{job.attemptCount}/{job.maxAttempts}
							</td>
							<td class="px-3 py-2 text-xs">
								{formatDate(job.createdUtc)}
							</td>
							<td class="px-3 py-2 text-right">
								<Button size="sm" variant="ghost" onclick={() => onSelect(job)} {disabled}>
									View
								</Button>
							</td>
						</tr>
					{/each}
				{/if}
			</tbody>
		</table>
	</div>

	<div class="flex items-center justify-between text-xs text-muted-foreground">
		<span>
			Showing {jobs.length} of {totalCount} jobs — page {page} of {Math.max(totalPages, 1)}
		</span>
		<div class="flex gap-2">
			<Button
				size="sm"
				variant="outline"
				disabled={disabled || page <= 1 || loading}
				onclick={() => onPageChange(page - 1)}
			>
				Previous
			</Button>
			<Button
				size="sm"
				variant="outline"
				disabled={disabled || page >= totalPages || loading}
				onclick={() => onPageChange(page + 1)}
			>
				Next
			</Button>
		</div>
	</div>
</div>
