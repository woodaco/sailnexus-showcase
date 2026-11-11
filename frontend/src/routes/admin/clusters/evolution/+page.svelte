<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw } from '@lucide/svelte';
	import { AdminPage, AdminSection, AdminLoading, AdminError, AdminEmpty } from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const listSlot = $derived(clusterAdminStore.state.list);
	const lineageSlot = $derived(clusterAdminStore.state.lineage);
	const clusters = $derived(listSlot.data?.items ?? []);

	let selectedKey = $state<string | null>(null);

	$effect(() => {
		if (!selectedKey && clusters.length > 0) {
			selectedKey = clusters[0].key;
			clusterAdminStore.loadLineage(clusters[0].key);
		}
	});

	function choose(key: string) {
		selectedKey = key;
		clusterAdminStore.loadLineage(key);
	}

	onMount(() => {
		clusterAdminStore.loadList({ page: 1, pageSize: 100, sort: 'size' });
	});

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}

	function fmtTime(iso: string): string {
		return new Date(iso).toLocaleString();
	}
</script>

<svelte:head>
	<title>Cluster evolution — Admin</title>
</svelte:head>

<AdminPage
	title="Cluster evolution"
	description="A cluster's life across recluster runs: where the key first appeared, how size and coherence drifted, what parent it inherited from."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Evolution' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => { if (selectedKey) clusterAdminStore.loadLineage(selectedKey); }}
			disabled={lineageSlot.loading}
		>
			<RefreshCw class="h-4 w-4 {lineageSlot.loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<AdminSection title="Lineage">
		<div class="flex flex-col gap-4 md:flex-row" data-testid="cluster-evolution-page">
			<aside class="w-full max-w-xs">
				<label class="mb-1 block text-xs font-medium text-cyan-200" for="lineage-cluster-picker">
					Cluster
				</label>
				{#if listSlot.loading && clusters.length === 0}
					<AdminLoading label="Loading clusters…" />
				{:else if clusters.length === 0}
					<AdminEmpty title="No clusters" description="Trigger a recluster first." />
				{:else}
					<select
						id="lineage-cluster-picker"
						class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100"
						bind:value={selectedKey}
						onchange={() => { if (selectedKey) choose(selectedKey); }}
					>
						{#each clusters as c (c.key)}
							<option value={c.key}>{c.label || c.key} ({c.size})</option>
						{/each}
					</select>
				{/if}
			</aside>

			<div class="flex-1">
				{#if lineageSlot.loading && !lineageSlot.data}
					<AdminLoading label="Loading lineage…" />
				{:else if lineageSlot.error}
					<AdminError
						title="Couldn't load lineage"
						message={lineageSlot.error}
						onRetry={() => { if (selectedKey) clusterAdminStore.loadLineage(selectedKey); }}
					/>
				{:else if lineageSlot.data && lineageSlot.data.history.length > 0}
					<ol
						class="relative ml-3 border-l-2 border-cyan-400/20"
						data-testid="cluster-evolution-timeline"
					>
						{#each lineageSlot.data.history as point (point.analysisId)}
							<li class="relative mb-4 pl-4">
								<span
									class="absolute -left-[7px] top-1 h-3 w-3 rounded-full border-2 border-slate-950 bg-cyan-400"
								></span>
								<header class="flex flex-wrap items-baseline gap-2 text-sm">
									<span class="font-mono text-cyan-100">
										Analysis #{point.analysisId}
									</span>
									<span class="text-[11px] text-cyan-300/60">
										{fmtTime(point.analysisCreatedAt)}
									</span>
									{#if point.parentKey}
										<span class="font-mono text-[11px] text-amber-300/80">
											↑ parent {point.parentKey}
										</span>
									{:else}
										<span class="rounded bg-emerald-500/20 px-1 text-[9px] text-emerald-200">
											BORN
										</span>
									{/if}
								</header>
								<dl class="mt-1 grid grid-cols-3 gap-2 text-xs">
									<div>
										<dt class="text-cyan-300/60">Size</dt>
										<dd class="font-mono text-cyan-50">
											{point.size.toLocaleString()}
										</dd>
									</div>
									<div>
										<dt class="text-cyan-300/60">Coherence</dt>
										<dd class="font-mono text-cyan-50">{fmtScore(point.coherence)}</dd>
									</div>
									<div>
										<dt class="text-cyan-300/60">Silhouette</dt>
										<dd class="font-mono text-cyan-50">{fmtScore(point.silhouette)}</dd>
									</div>
								</dl>
							</li>
						{/each}
					</ol>
				{:else if lineageSlot.data}
					<AdminEmpty title="No history" description="This cluster has only ever appeared in one analysis." />
				{/if}
			</div>
		</div>
	</AdminSection>
</AdminPage>
