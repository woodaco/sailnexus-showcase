<script lang="ts">
	import { AdminSection, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const slot = $derived(clusterAdminStore.state.overview);
	const data = $derived(slot.data);

	function fmtNum(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toLocaleString();
	}

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}

	function fmtPct(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `${n.toFixed(1)}%`;
	}

	function fmtTime(iso: string | null): string {
		if (!iso) return '—';
		return new Date(iso).toLocaleString();
	}
</script>

<AdminSection title="Active analysis">
	{#if slot.loading && !data}
		<AdminLoading label="Loading overview…" />
	{:else if slot.error}
		<AdminError
			title="Couldn't load overview"
			message={slot.error}
			onRetry={() => clusterAdminStore.loadOverview()}
		/>
	{:else if data}
		<div class="grid grid-cols-2 gap-3 md:grid-cols-4" data-testid="cluster-overview-cards">
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/70">Clusters</div>
				<div class="mt-1 font-mono text-2xl font-semibold text-cyan-50" data-testid="overview-cluster-count">
					{fmtNum(data.clusterCount)}
				</div>
				<div class="mt-0.5 text-[10px] text-cyan-300/60">
					{fmtNum(data.itemCount)} items · {fmtNum(data.outlierClusterCount)} outliers
				</div>
			</div>
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/70">Avg silhouette</div>
				<div class="mt-1 font-mono text-2xl font-semibold text-cyan-50" data-testid="overview-avg-silhouette">
					{fmtScore(data.averageSilhouette)}
				</div>
				<div class="mt-0.5 text-[10px] text-cyan-300/60">
					coherence {fmtScore(data.averageCoherence)}
				</div>
			</div>
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/70">Embedding coverage</div>
				<div class="mt-1 font-mono text-2xl font-semibold text-cyan-50" data-testid="overview-coverage">
					{fmtPct(data.embeddingCoveragePercent)}
				</div>
				<div class="mt-0.5 text-[10px] text-cyan-300/60">
					drift {fmtNum(data.qdrantSqlDriftCount)}
				</div>
			</div>
			<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
				<div class="text-xs uppercase tracking-wide text-cyan-300/70">Algorithm</div>
				<div class="mt-1 font-mono text-sm text-cyan-100" data-testid="overview-algorithm">
					{data.activeAnalysisAlgorithm ?? '—'}
				</div>
				<div class="mt-0.5 text-[10px] text-cyan-300/60">
					{fmtTime(data.activeAnalysisCreatedAt)}
				</div>
			</div>
		</div>

		{#if data.recentAnalyses.length > 0}
			<div class="mt-4 overflow-hidden rounded-md border border-cyan-400/10">
				<table class="w-full text-sm">
					<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
						<tr>
							<th class="px-3 py-2">Analysis</th>
							<th class="px-3 py-2 text-right">Clusters</th>
							<th class="px-3 py-2 text-right">Items</th>
							<th class="hidden px-3 py-2 text-right md:table-cell">Silhouette</th>
							<th class="hidden px-3 py-2 text-right md:table-cell">Coherence</th>
							<th class="px-3 py-2 text-right">When</th>
						</tr>
					</thead>
					<tbody>
						{#each data.recentAnalyses as analysis (analysis.id)}
							<tr
								class="border-t border-cyan-400/5"
								class:bg-cyan-400={false}
								class:bg-cyan-400-5={analysis.isActive}
								data-testid="recent-analysis-row"
							>
								<td class="px-3 py-1.5">
									<div class="flex min-w-0 flex-col">
										<span class="truncate text-cyan-100">{analysis.algorithm ?? 'unknown'}</span>
										<span class="truncate font-mono text-[10px] text-cyan-300/60">
											{analysis.analysisId}
											{#if analysis.isActive}
												<span class="ml-1 rounded bg-emerald-500/20 px-1 text-[9px] text-emerald-200">
													ACTIVE
												</span>
											{/if}
										</span>
									</div>
								</td>
								<td class="px-3 py-1.5 text-right font-mono text-cyan-50">
									{fmtNum(analysis.clusterCount)}
								</td>
								<td class="px-3 py-1.5 text-right font-mono text-cyan-50">
									{fmtNum(analysis.itemCount)}
								</td>
								<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
									{fmtScore(analysis.averageSilhouette)}
								</td>
								<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">
									{fmtScore(analysis.averageCoherence)}
								</td>
								<td class="px-3 py-1.5 text-right font-mono text-[11px] text-cyan-200">
									{fmtTime(analysis.createdAt)}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
		{:else}
			<p class="mt-3 text-sm text-cyan-300/70">
				No analyses yet. Trigger an initial recluster below to populate the cluster catalog.
			</p>
		{/if}
	{/if}
</AdminSection>

<style>
	tr.bg-cyan-400-5 {
		background-color: color-mix(in oklab, var(--color-cyan-400) 5%, transparent);
	}
</style>
