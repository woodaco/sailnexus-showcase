<script lang="ts">
	import { goto } from '$app/navigation';
	import { AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import type { ClusterListQuery } from '$lib/types/clusterAdmin';

	const slot = $derived(clusterAdminStore.state.list);
	const data = $derived(slot.data);

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}

	function fmtPrice(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `$${Math.round(n).toLocaleString()}`;
	}

	function openCluster(key: string) {
		goto(`/admin/clusters/${encodeURIComponent(key)}`);
	}

	function onSort(sort: ClusterListQuery['sort']) {
		clusterAdminStore.loadList({ sort, page: 1 });
	}

	function onFilter(e: Event) {
		const value = (e.target as HTMLInputElement).value;
		clusterAdminStore.loadList({ filter: value || undefined, page: 1 });
	}

	function onPage(delta: number) {
		if (!data) return;
		const page = Math.max(1, slot.query.page + delta);
		clusterAdminStore.loadList({ page });
	}
</script>

<div class="flex flex-col gap-3" data-testid="cluster-browse-grid">
	<div class="flex flex-wrap items-center gap-2">
		<input
			type="search"
			placeholder="Filter by label, key, theme, market…"
			class="min-w-[280px] flex-1 rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100 placeholder:text-cyan-300/40 focus:border-cyan-400/60 focus:outline-none"
			oninput={onFilter}
			data-testid="cluster-browse-filter"
		/>
		<div class="flex items-center gap-1 text-xs text-cyan-300/70">
			<span>Sort:</span>
			{#each [
				{ id: 'size', label: 'Size' },
				{ id: 'coherence', label: 'Coherence' },
				{ id: 'silhouette', label: 'Silhouette' },
				{ id: 'priceP50', label: 'Median price' },
				{ id: 'label', label: 'Label' }
			] as opt (opt.id)}
				<button
					type="button"
					class="rounded border border-cyan-400/15 px-2 py-1 text-[11px] hover:bg-cyan-400/10"
					class:bg-cyan-400-10={slot.query.sort === opt.id}
					onclick={() => onSort(opt.id as ClusterListQuery['sort'])}
				>
					{opt.label}
				</button>
			{/each}
		</div>
	</div>

	{#if slot.loading && !data}
		<AdminLoading label="Loading clusters…" />
	{:else if slot.error}
		<AdminError
			title="Couldn't load clusters"
			message={slot.error}
			onRetry={() => clusterAdminStore.loadList()}
		/>
	{:else if data && data.items.length === 0}
		<p class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-4 text-sm text-cyan-300/70">
			No clusters in the active analysis yet. Trigger a recluster from the overview tab.
		</p>
	{:else if data}
		<div class="overflow-hidden rounded-md border border-cyan-400/10">
			<table class="w-full text-sm">
				<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
					<tr>
						<th class="px-3 py-2">Cluster</th>
						<th class="px-3 py-2 text-right">Size</th>
						<th class="hidden px-3 py-2 text-right sm:table-cell">Coherence</th>
						<th class="hidden px-3 py-2 text-right md:table-cell">Silhouette</th>
						<th class="hidden px-3 py-2 text-right md:table-cell">Median price</th>
						<th class="hidden px-3 py-2 lg:table-cell">Category</th>
					</tr>
				</thead>
				<tbody>
					{#each data.items as cluster (cluster.key)}
						<tr
							class="cursor-pointer border-t border-cyan-400/5 hover:bg-cyan-400/5"
							onclick={() => openCluster(cluster.key)}
							data-testid="cluster-row"
							data-cluster-key={cluster.key}
						>
							<td class="px-3 py-1.5">
								<div class="flex min-w-0 flex-col">
									<span class="truncate text-cyan-100">{cluster.label || cluster.key}</span>
									<span class="truncate font-mono text-[10px] text-cyan-300/60">
										{cluster.key}
										{#if cluster.parentKey}
											<span class="ml-1 text-amber-300/80">↑ {cluster.parentKey}</span>
										{/if}
										{#if cluster.isOutlier}
											<span class="ml-1 rounded bg-amber-500/20 px-1 text-[9px] text-amber-200">
												OUTLIER
											</span>
										{/if}
									</span>
								</div>
							</td>
							<td class="px-3 py-1.5 text-right font-mono text-cyan-50">
								{cluster.size.toLocaleString()}
							</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 sm:table-cell">
								{fmtScore(cluster.coherenceScore)}
							</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
								{fmtScore(cluster.silhouetteScore)}
							</td>
							<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
								{fmtPrice(cluster.centroidPriceP50)}
							</td>
							<td class="hidden truncate px-3 py-1.5 text-cyan-300/80 lg:table-cell">
								{cluster.marketCategory ?? '—'}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>

		<div class="flex items-center justify-between text-xs text-cyan-300/70" data-testid="cluster-browse-pagination">
			<span>
				Page {data.page} of {Math.max(1, Math.ceil(data.totalCount / data.pageSize))} —
				{data.totalCount.toLocaleString()} total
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

<style>
	.bg-cyan-400-10 {
		background-color: color-mix(in oklab, var(--color-cyan-400) 10%, transparent);
	}
</style>
