<script lang="ts">
	import { AlertOctagon, Move } from '@lucide/svelte';
	import { AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { MemberListQuery } from '$lib/types/clusterAdmin';
	import ClusterMoveItemsModal from './ClusterMoveItemsModal.svelte';

	const log = logger.scoped('ClusterMembersTable');

	interface Props {
		clusterKey: string;
	}
	let { clusterKey }: Props = $props();

	let togglingId = $state<number | null>(null);
	let selectedIds = $state<Set<number>>(new Set());
	let moveModalOpen = $state(false);

	function toggleSelect(id: number, checked: boolean) {
		const next = new Set(selectedIds);
		if (checked) next.add(id);
		else next.delete(id);
		selectedIds = next;
	}

	function toggleAll(checked: boolean) {
		if (!checked) {
			selectedIds = new Set();
			return;
		}
		const ids = clusterAdminStore.state.members.data?.items.map((m) => m.id) ?? [];
		selectedIds = new Set(ids);
	}

	function clearSelection() {
		selectedIds = new Set();
	}

	const selectedArray = $derived(Array.from(selectedIds));
	const allOnPageSelected = $derived(() => {
		const items = clusterAdminStore.state.members.data?.items ?? [];
		return items.length > 0 && items.every((m) => selectedIds.has(m.id));
	});

	async function toggleOutlier(memberId: number, currentlyOutlier: boolean) {
		togglingId = memberId;
		try {
			await clusterAdminStore.markItemOutlier(clusterKey, memberId, !currentlyOutlier);
			toastStore.success(
				currentlyOutlier ? 'Outlier cleared' : 'Marked as outlier',
				currentlyOutlier
					? 'Item rejoins coherence aggregates.'
					: 'Item is excluded from coherence + centroid computation.'
			);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Toggle failed';
			toastStore.error('Could not update outlier flag', msg);
			log.error('toggle outlier failed', { err });
		} finally {
			togglingId = null;
		}
	}

	const slot = $derived(clusterAdminStore.state.members);
	const data = $derived(slot.data);

	function fmtPrice(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `$${Math.round(n).toLocaleString()}`;
	}

	function fmtNum(n: number | null | undefined, digits = 0): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(digits);
	}

	function onSort(sort: MemberListQuery['sort']) {
		selectedIds = new Set();
		clusterAdminStore.loadMembers(clusterKey, { sort, page: 1 });
	}

	function onPage(delta: number) {
		const page = Math.max(1, slot.query.page + delta);
		// Selection is page-scoped — bulk actions act on items the admin can
		// see right now. Carrying selection across pages produced silent
		// "X moved out of Y" surprises in QA. (Audit finding BLOCKER.)
		selectedIds = new Set();
		clusterAdminStore.loadMembers(clusterKey, { page });
	}
</script>

<div class="flex flex-col gap-3" data-testid="cluster-members-table">
	{#if selectedIds.size > 0}
		<div
			class="flex flex-wrap items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400-10 px-3 py-2 text-xs"
			data-testid="cluster-bulk-actions"
		>
			<span class="font-medium text-cyan-100">
				{selectedIds.size} selected
			</span>
			<button
				type="button"
				class="inline-flex items-center gap-1 rounded-md border border-cyan-400/40 bg-cyan-500/20 px-2 py-1 text-cyan-50 hover:bg-cyan-500/30"
				onclick={() => (moveModalOpen = true)}
				data-testid="cluster-bulk-move"
			>
				<Move class="h-3 w-3" />
				Move to…
			</button>
			<button
				type="button"
				class="rounded-md border border-cyan-400/15 bg-slate-900/40 px-2 py-1 text-cyan-300/80 hover:text-cyan-100"
				onclick={clearSelection}
			>
				Clear
			</button>
		</div>
	{/if}

	<div class="flex items-center gap-2 text-xs text-cyan-300/70">
		<span>Sort:</span>
		{#each [
			{ id: 'similarity', label: 'Similarity' },
			{ id: 'priceResidual', label: 'Best deal' },
			{ id: 'distance', label: 'Closest to centroid' }
		] as opt (opt.id)}
			<button
				type="button"
				class="rounded border border-cyan-400/15 px-2 py-1 text-[11px] hover:bg-cyan-400/10"
				class:bg-cyan-active={slot.query.sort === opt.id}
				onclick={() => onSort(opt.id as MemberListQuery['sort'])}
			>
				{opt.label}
			</button>
		{/each}
	</div>

	{#if slot.loading && !data}
		<AdminLoading label="Loading members…" />
	{:else if slot.error}
		<AdminError
			title="Couldn't load members"
			message={slot.error}
			onRetry={() => clusterAdminStore.loadMembers(clusterKey)}
		/>
	{:else if data && data.items.length === 0}
		<p class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-4 text-sm text-cyan-300/70">
			This cluster has no members.
		</p>
	{:else if data}
		<div class="overflow-x-auto rounded-md border border-cyan-400/10">
			<table class="w-full text-sm">
				<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
					<tr>
						<th class="w-8 px-2 py-2">
							<input
								type="checkbox"
								class="h-3 w-3 cursor-pointer rounded border-cyan-400/40 bg-slate-900"
								checked={allOnPageSelected()}
								onchange={(e) => toggleAll((e.target as HTMLInputElement).checked)}
								aria-label="Select all on page"
								data-testid="member-select-all"
							/>
						</th>
						<th class="px-3 py-2">Boat</th>
						<th class="px-3 py-2 text-right">Price</th>
						<th class="hidden px-3 py-2 text-right sm:table-cell">Year</th>
						<th class="hidden px-3 py-2 text-right md:table-cell">Length</th>
						<th class="px-3 py-2 text-right">Similarity</th>
						<th class="hidden px-3 py-2 text-right md:table-cell">Distance</th>
						<th class="hidden px-3 py-2 text-right md:table-cell">Residual</th>
						<th class="px-2 py-2"></th>
					</tr>
				</thead>
				<tbody>
					{#each data.items as member (member.id)}
						<tr
							class="border-t border-cyan-400/5"
							data-testid="cluster-member-row"
							class:bg-cyan-400-5={selectedIds.has(member.id)}
						>
							<td class="w-8 px-2 py-1.5">
								<input
									type="checkbox"
									class="h-3 w-3 cursor-pointer rounded border-cyan-400/40 bg-slate-900"
									checked={selectedIds.has(member.id)}
									onchange={(e) => toggleSelect(member.id, (e.target as HTMLInputElement).checked)}
									aria-label="Select member {member.id}"
									data-testid="member-select"
									data-member-id={member.id}
								/>
							</td>
							<td class="px-3 py-1.5">
								<div class="flex min-w-0 flex-col">
									{#if member.url}
										<a
											class="truncate text-cyan-100 hover:underline"
											href={member.url}
											target="_blank"
											rel="noopener noreferrer"
										>
											{member.title}
										</a>
									{:else}
										<span class="truncate text-cyan-100">{member.title}</span>
									{/if}
									<span class="truncate text-[10px] text-cyan-300/60">
										{member.make ?? ''} {member.model ?? ''}
										{#if member.isRepresentative}
											<span class="ml-1 rounded bg-cyan-500/20 px-1 text-[9px] text-cyan-200">
												REP
											</span>
										{/if}
										{#if member.isOutlier}
											<span class="ml-1 rounded bg-amber-500/20 px-1 text-[9px] text-amber-200">
												OUTLIER
											</span>
										{/if}
									</span>
								</div>
							</td>
							<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{fmtPrice(member.price)}</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 sm:table-cell">
								{member.year ?? '—'}
							</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
								{member.length ?? '—'}
							</td>
							<td class="px-3 py-1.5 text-right font-mono text-cyan-50">
								{fmtNum(member.similarityScore, 3)}
							</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
								{fmtNum(member.distanceFromCentroid, 4)}
							</td>
							<td
								class="hidden px-3 py-1.5 text-right font-mono md:table-cell"
								class:text-emerald-300={(member.priceResidual ?? 0) > 0}
								class:text-red-300={(member.priceResidual ?? 0) < 0}
								class:text-cyan-50={(member.priceResidual ?? 0) === 0}
							>
								{fmtPrice(member.priceResidual)}
							</td>
							<td class="px-2 py-1.5 text-right">
								<button
									type="button"
									class="rounded p-1 text-cyan-300/60 hover:bg-amber-400/15 hover:text-amber-200 disabled:opacity-40"
									class:text-amber-300={member.isOutlier}
									onclick={() => toggleOutlier(member.id, member.isOutlier)}
									disabled={togglingId === member.id}
									title={member.isOutlier ? 'Clear outlier flag' : 'Mark as outlier'}
									data-testid="member-outlier-toggle"
									data-member-id={member.id}
								>
									<AlertOctagon class="h-3.5 w-3.5" />
								</button>
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>

		<div class="flex items-center justify-between text-xs text-cyan-300/70">
			<span>
				Showing {data.items.length} of {data.totalCount.toLocaleString()} members
			</span>
			<div class="flex gap-1">
				<button
					type="button"
					class="rounded border border-cyan-400/15 px-2 py-1 hover:bg-cyan-400/10 disabled:opacity-40"
					disabled={data.page <= 1}
					onclick={() => onPage(-1)}
				>
					← Prev
				</button>
				<button
					type="button"
					class="rounded border border-cyan-400/15 px-2 py-1 hover:bg-cyan-400/10 disabled:opacity-40"
					disabled={data.page * data.pageSize >= data.totalCount}
					onclick={() => onPage(1)}
				>
					Next →
				</button>
			</div>
		</div>
	{/if}
</div>

<ClusterMoveItemsModal
	open={moveModalOpen}
	sourceKey={clusterKey}
	itemIds={selectedArray}
	onClose={() => (moveModalOpen = false)}
	onMoved={() => { clearSelection(); }}
/>

<style>
	.bg-cyan-active {
		background-color: color-mix(in oklab, var(--color-cyan-400) 12%, transparent);
	}
	.bg-cyan-400-10 {
		background-color: color-mix(in oklab, var(--color-cyan-400) 10%, transparent);
	}
	tr.bg-cyan-400-5 {
		background-color: color-mix(in oklab, var(--color-cyan-400) 6%, transparent);
	}
</style>
