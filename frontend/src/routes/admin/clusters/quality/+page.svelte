<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw } from '@lucide/svelte';
	import { AdminPage, AdminSection, AdminLoading, AdminError, AdminEmpty } from '$lib/components/admin/shell';
	import ClusterHistogramBars from '$lib/components/admin/clusters/ClusterHistogramBars.svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const overviewSlot = $derived(clusterAdminStore.state.overview);
	const listSlot = $derived(clusterAdminStore.state.list);
	const qualitySlot = $derived(clusterAdminStore.state.quality);

	let selectedKey = $state<string | null>(null);
	const clusters = $derived(listSlot.data?.items ?? []);

	$effect(() => {
		if (!selectedKey && clusters.length > 0) {
			selectedKey = clusters[0].key;
			clusterAdminStore.loadQuality(clusters[0].key);
		}
	});

	function chooseCluster(key: string) {
		selectedKey = key;
		clusterAdminStore.loadQuality(key);
	}

	onMount(() => {
		clusterAdminStore.loadOverview();
		clusterAdminStore.loadList({ page: 1, pageSize: 100, sort: 'size' });
	});

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}
</script>

<svelte:head>
	<title>Cluster quality — Admin</title>
</svelte:head>

<AdminPage
	title="Cluster quality"
	description="Per-cluster silhouette, coherence, and intra-cluster price residual distributions."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Quality' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => { if (selectedKey) clusterAdminStore.loadQuality(selectedKey); }}
			disabled={qualitySlot.loading}
		>
			<RefreshCw class="h-4 w-4 {qualitySlot.loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<div class="flex flex-col gap-6" data-testid="cluster-quality-page">
		<AdminSection title="Global aggregates">
			{#if overviewSlot.loading && !overviewSlot.data}
				<AdminLoading label="Loading overview…" />
			{:else if overviewSlot.error}
				<AdminError
					title="Couldn't load overview"
					message={overviewSlot.error}
					onRetry={() => clusterAdminStore.loadOverview()}
				/>
			{:else if overviewSlot.data}
				<dl class="grid grid-cols-2 gap-3 md:grid-cols-4 text-sm">
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<dt class="text-xs uppercase tracking-wide text-cyan-300/70">Avg silhouette</dt>
						<dd class="mt-1 font-mono text-2xl text-cyan-50" data-testid="quality-global-silhouette">
							{fmtScore(overviewSlot.data.averageSilhouette)}
						</dd>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<dt class="text-xs uppercase tracking-wide text-cyan-300/70">Avg coherence</dt>
						<dd class="mt-1 font-mono text-2xl text-cyan-50" data-testid="quality-global-coherence">
							{fmtScore(overviewSlot.data.averageCoherence)}
						</dd>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<dt class="text-xs uppercase tracking-wide text-cyan-300/70">Cluster count</dt>
						<dd class="mt-1 font-mono text-2xl text-cyan-50">
							{overviewSlot.data.clusterCount.toLocaleString()}
						</dd>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<dt class="text-xs uppercase tracking-wide text-cyan-300/70">Outlier clusters</dt>
						<dd class="mt-1 font-mono text-2xl text-cyan-50">
							{overviewSlot.data.outlierClusterCount.toLocaleString()}
						</dd>
					</div>
				</dl>
			{/if}
		</AdminSection>

		<AdminSection title="Per-cluster distributions">
			<div class="flex flex-col gap-4 md:flex-row">
				<aside class="w-full max-w-xs">
					<label class="mb-1 block text-xs font-medium text-cyan-200" for="quality-cluster-picker">
						Cluster
					</label>
					{#if listSlot.loading && clusters.length === 0}
						<AdminLoading label="Loading clusters…" />
					{:else if clusters.length === 0}
						<AdminEmpty title="No clusters" description="Trigger a recluster first." />
					{:else}
						<select
							id="quality-cluster-picker"
							class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100"
							bind:value={selectedKey}
							onchange={() => { if (selectedKey) chooseCluster(selectedKey); }}
							data-testid="quality-cluster-picker"
						>
							{#each clusters as c (c.key)}
								<option value={c.key}>{c.label || c.key} ({c.size})</option>
							{/each}
						</select>
						<p class="mt-1 text-[11px] text-cyan-300/60">
							{clusters.length} clusters in the active analysis.
						</p>
					{/if}
				</aside>

				<div class="flex-1">
					{#if qualitySlot.loading && !qualitySlot.data}
						<AdminLoading label="Loading quality…" />
					{:else if qualitySlot.error}
						<AdminError
							title="Couldn't load quality"
							message={qualitySlot.error}
							onRetry={() => { if (selectedKey) clusterAdminStore.loadQuality(selectedKey); }}
						/>
					{:else if qualitySlot.data}
						<div class="grid grid-cols-1 gap-4 lg:grid-cols-3" data-testid="quality-histograms">
							<ClusterHistogramBars
								buckets={qualitySlot.data.silhouetteHistogram}
								title="Silhouette per item"
								xLabel="-1 → 1 (higher = better fit)"
							/>
							<ClusterHistogramBars
								buckets={qualitySlot.data.priceResidualHistogram}
								title="Price residual"
								xLabel="$ vs centroid median (>0 = underpriced)"
							/>
							<ClusterHistogramBars
								buckets={qualitySlot.data.distanceDistribution}
								title="Distance from centroid"
								xLabel="0 → 1 (lower = closer)"
							/>
						</div>
						<p class="mt-3 text-[11px] text-cyan-300/60">
							Silhouette histogram uses Python's /clusters/quality endpoint when available, with a similarity-derived fallback if the Python service is unreachable
							wires Python's <code class="rounded bg-slate-900/60 px-1">/clusters/quality</code>
							for true silhouette per item.
						</p>
					{/if}
				</div>
			</div>
		</AdminSection>
	</div>
</AdminPage>
