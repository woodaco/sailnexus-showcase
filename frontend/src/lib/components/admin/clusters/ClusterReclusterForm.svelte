<script lang="ts">
	import { ChevronDown, ChevronRight, Play, RefreshCw } from '@lucide/svelte';
	import {
		defaultReclusterRequest,
		triggerRecluster,
		type ReclusterRequest,
		type ReclusterResponse
	} from '$lib/services/marketMapAdminService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const log = logger.scoped('ClusterReclusterForm');

	let request = $state<ReclusterRequest>(defaultReclusterRequest());
	let advancedOpen = $state(false);
	let triggering = $state(false);
	let lastResponse = $state<ReclusterResponse | null>(null);

	const weightsSumOk = $derived(
		Math.abs(request.semanticWeight + request.marketWeight - 1.0) < 0.05
	);
	const weightsSum = $derived(request.semanticWeight + request.marketWeight);
	const canSubmit = $derived(!triggering && weightsSumOk);

	const algorithmDescriptions: Record<ReclusterRequest['algorithm'], string> = {
		KMeans: 'Spherical clusters, equal variance. Fast and deterministic with seed.',
		DBSCAN: 'Density-based — handles arbitrary shapes and detects outliers natively.',
		Hierarchical: 'Bottom-up agglomerative clustering. Good for natural taxonomies.',
		SemanticHybrid: 'Embedding similarity + price/year features. Default for balanced market segments.',
		MarketBased: 'Weights price + size dimensions over embeddings. Best for buyer-facing segments.'
	};

	function resetRequest() {
		request = defaultReclusterRequest();
	}

	async function submit(e: Event) {
		e.preventDefault();
		if (!canSubmit) return;
		triggering = true;
		try {
			const res = await triggerRecluster(request);
			lastResponse = res;
			if (res.alreadyRunning) {
				toastStore.warning(
					'Recluster already running',
					`Analysis ${res.analysisId} is still in progress. Wait for it to finish before starting another.`
				);
			} else {
				toastStore.success(
					'Recluster enqueued',
					`Analysis ${res.analysisId} will update the overview when it completes.`
				);
				// Refresh overview now so admins see the new "in flight" analysis
				// row appear. Slice 7 wires live SignalR progress here.
				void clusterAdminStore.loadOverview();
			}
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Recluster failed';
			toastStore.error('Could not trigger recluster', msg);
			log.error('trigger failed', { err });
		} finally {
			triggering = false;
		}
	}
</script>

<form class="flex flex-col gap-4" onsubmit={submit} data-testid="cluster-recluster-form">
	<div class="grid grid-cols-1 gap-4 md:grid-cols-2">
		<div>
			<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-algorithm-select">
				Algorithm
			</label>
			<select
				id="cluster-algorithm-select"
				bind:value={request.algorithm}
				class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none"
				data-testid="cluster-algorithm-select"
			>
				<option value="SemanticHybrid">Semantic hybrid (default)</option>
				<option value="KMeans">KMeans</option>
				<option value="DBSCAN">DBSCAN</option>
				<option value="Hierarchical">Hierarchical</option>
				<option value="MarketBased">Market-based</option>
			</select>
			<p class="mt-1 text-xs text-cyan-300/60">
				{algorithmDescriptions[request.algorithm]}
			</p>
		</div>

		<div>
			<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-similarity">
				Similarity threshold: <span class="font-mono">{request.similarityThreshold.toFixed(2)}</span>
			</label>
			<input
				id="cluster-similarity"
				type="range"
				min="0"
				max="1"
				step="0.05"
				bind:value={request.similarityThreshold}
				class="w-full accent-cyan-400"
			/>
			<p class="mt-1 text-xs text-cyan-300/60">
				Minimum centroid similarity for a boat to join a cluster.
			</p>
		</div>

		<div>
			<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-semantic-weight">
				Semantic weight: <span class="font-mono">{request.semanticWeight.toFixed(2)}</span>
			</label>
			<input
				id="cluster-semantic-weight"
				type="range"
				min="0"
				max="1"
				step="0.05"
				bind:value={request.semanticWeight}
				class="w-full accent-cyan-400"
			/>
		</div>

		<div>
			<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-market-weight">
				Market weight: <span class="font-mono">{request.marketWeight.toFixed(2)}</span>
			</label>
			<input
				id="cluster-market-weight"
				type="range"
				min="0"
				max="1"
				step="0.05"
				bind:value={request.marketWeight}
				class="w-full accent-cyan-400"
			/>
			{#if !weightsSumOk}
				<p class="mt-1 text-xs text-amber-300" data-testid="cluster-weight-sum-warning">
					Weights sum to <span class="font-mono">{weightsSum.toFixed(2)}</span> — should be near 1.0 for sensible scaling.
				</p>
			{/if}
		</div>
	</div>

	<button
		type="button"
		class="inline-flex items-center gap-1 self-start text-xs font-medium text-cyan-300/80 hover:text-cyan-100"
		onclick={() => (advancedOpen = !advancedOpen)}
		aria-expanded={advancedOpen}
	>
		{#if advancedOpen}
			<ChevronDown class="h-3 w-3" />
		{:else}
			<ChevronRight class="h-3 w-3" />
		{/if}
		Advanced parameters
	</button>

	{#if advancedOpen}
		<div
			class="grid grid-cols-1 gap-4 rounded-md border border-cyan-400/10 bg-slate-900/30 p-4 md:grid-cols-2"
			data-testid="cluster-advanced-panel"
		>
			<div>
				<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-min-cluster">
					Min cluster size
				</label>
				<input
					id="cluster-min-cluster"
					type="number"
					min="2"
					max="200"
					bind:value={request.minClusterSize}
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 font-mono text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none"
				/>
			</div>
			<div>
				<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-max-clusters">
					Max clusters
				</label>
				<input
					id="cluster-max-clusters"
					type="number"
					min="2"
					max="500"
					bind:value={request.maxClusters}
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 font-mono text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none"
				/>
			</div>
			<div>
				<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-random-seed">
					Random seed
				</label>
				<input
					id="cluster-random-seed"
					type="number"
					bind:value={request.randomSeed}
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 font-mono text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none"
				/>
				<p class="mt-1 text-xs text-cyan-300/60">
					Same seed + same inputs → byte-equal cluster assignments.
				</p>
			</div>
			<div>
				<label class="mb-1 block text-xs font-medium text-cyan-200" for="cluster-max-listings">
					Max listings (0 = all)
				</label>
				<input
					id="cluster-max-listings"
					type="number"
					min="0"
					max="100000"
					bind:value={request.maxListings}
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 font-mono text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none"
				/>
			</div>
			<label
				class="flex cursor-pointer items-center gap-2 self-end text-xs font-medium text-cyan-200"
			>
				<input
					type="checkbox"
					bind:checked={request.enableOutlierDetection}
					class="h-4 w-4 rounded border-cyan-400/40 bg-slate-900 text-cyan-400 focus:ring-cyan-400"
				/>
				Enable outlier detection
			</label>
		</div>
	{/if}

	<div class="flex flex-wrap items-center gap-2 border-t border-cyan-400/10 pt-3">
		<button
			type="submit"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/50 bg-cyan-500/20 px-4 py-1.5 text-sm font-medium text-cyan-50 hover:bg-cyan-500/30 disabled:opacity-50"
			disabled={!canSubmit}
			data-testid="cluster-recluster-submit"
		>
			{#if triggering}
				<RefreshCw class="h-4 w-4 animate-spin" />
				Triggering…
			{:else}
				<Play class="h-4 w-4" />
				Trigger recluster
			{/if}
		</button>
		<button
			type="button"
			class="rounded-md border border-cyan-400/15 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-300/80 hover:text-cyan-100"
			onclick={resetRequest}
			disabled={triggering}
		>
			Reset to defaults
		</button>

		{#if lastResponse}
			<div class="ml-auto text-xs font-mono text-cyan-300/80" data-testid="cluster-last-analysis">
				Last: <span class="text-cyan-100">{lastResponse.analysisId}</span>
				{#if lastResponse.alreadyRunning}
					<span class="ml-2 text-amber-300">already running</span>
				{:else}
					<span class="ml-2 text-emerald-300">enqueued</span>
				{/if}
			</div>
		{/if}
	</div>
</form>
