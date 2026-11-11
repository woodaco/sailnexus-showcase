<script lang="ts">
	import { Sparkles, Anchor, Users, Layers, AlertTriangle } from '@lucide/svelte';
	import type {
		SimilarBoatWatchCriteria,
		SimilarBoatSeed,
		AlertSubscription
	} from '$lib/services/apiService';

	interface Props {
		criteria: SimilarBoatWatchCriteria;
		alert?: AlertSubscription;
	}

	let { criteria = $bindable(), alert }: Props = $props();

	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = {
				seed: { $type: 'favorites' },
				similarityThreshold: 0.7,
				maxMatchesPerEvent: 10
			};
		}
		if (!criteria.seed) {
			criteria.seed = { $type: 'favorites' };
		}
	});

	let seedType = $derived(criteria?.seed?.$type ?? 'favorites');

	function setSeedType(type: SimilarBoatSeed['$type']) {
		if (!criteria) return;
		if (type === 'single') {
			criteria.seed = { $type: 'single', boatListingId: 0 };
		} else if (type === 'cluster') {
			criteria.seed = { $type: 'cluster', semanticClusterId: 0 };
		} else {
			criteria.seed = { $type: 'favorites' };
		}
	}

	// Heuristic: a SimilarBoatWatch with a $type:'single' seed and boatListingId=0
	// is pending until the clustering job assigns a real seed. We also surface
	// any name/description hint containing "pending" for robustness.
	let seedPending = $derived(
		(criteria?.seed?.$type === 'single' && (criteria.seed as { boatListingId: number }).boatListingId === 0) ||
			(criteria?.seed?.$type === 'cluster' &&
				(criteria.seed as { semanticClusterId: number }).semanticClusterId === 0) ||
			(alert?.description?.toLowerCase().includes('pending') ?? false)
	);

	const inputClass =
		'w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all';
	const labelClass =
		'flex items-center gap-1.5 text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1';

	const tabClass =
		'flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-sm border transition-colors cursor-pointer';
	const tabActive =
		'bg-ocean-100 dark:bg-ocean-900/40 border-ocean-300 dark:border-ocean-700 text-ocean-800 dark:text-ocean-200';
	const tabIdle =
		'bg-white dark:bg-neutral-800 border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-700';
</script>

<div class="space-y-3">
	{#if seedPending}
		<div
			class="flex items-start gap-2 p-3 rounded-lg bg-amber-50 dark:bg-amber-900/20 border border-amber-200 dark:border-amber-800 text-sm text-amber-800 dark:text-amber-200"
		>
			<AlertTriangle class="w-4 h-4 mt-0.5 shrink-0" />
			<span>
				Seed pending clustering — alert will activate once the seed has been processed.
			</span>
		</div>
	{/if}

	<div>
		<div class={labelClass}><Sparkles class="w-4 h-4" /> Seed source</div>
		<div class="flex flex-wrap gap-2">
			<button
				type="button"
				class="{tabClass} {seedType === 'favorites' ? tabActive : tabIdle}"
				onclick={() => setSeedType('favorites')}
			>
				<Users class="w-4 h-4" /> Favorites
			</button>
			<button
				type="button"
				class="{tabClass} {seedType === 'single' ? tabActive : tabIdle}"
				onclick={() => setSeedType('single')}
			>
				<Anchor class="w-4 h-4" /> Specific boat
			</button>
			<button
				type="button"
				class="{tabClass} {seedType === 'cluster' ? tabActive : tabIdle}"
				onclick={() => setSeedType('cluster')}
			>
				<Layers class="w-4 h-4" /> Cluster
			</button>
		</div>
	</div>

	{#if seedType === 'single' && criteria.seed.$type === 'single'}
		<div>
			<label for="sbw-seed-boat" class={labelClass}>Seed boat listing ID</label>
			<input
				id="sbw-seed-boat"
				type="number"
				min="0"
				bind:value={criteria.seed.boatListingId}
				class={inputClass}
			/>
		</div>
	{:else if seedType === 'cluster' && criteria.seed.$type === 'cluster'}
		<div>
			<label for="sbw-seed-cluster" class={labelClass}>Seed cluster ID</label>
			<input
				id="sbw-seed-cluster"
				type="number"
				min="0"
				bind:value={criteria.seed.semanticClusterId}
				class={inputClass}
			/>
		</div>
	{/if}

	<div>
		<label for="sbw-threshold" class={labelClass}>
			Similarity threshold ({((criteria?.similarityThreshold ?? 0.7) * 100).toFixed(0)}%)
		</label>
		<input
			id="sbw-threshold"
			type="range"
			min="0"
			max="1"
			step="0.01"
			bind:value={criteria.similarityThreshold}
			class="w-full accent-ocean-600"
		/>
	</div>

	<div>
		<label for="sbw-max" class={labelClass}>Max matches per event</label>
		<input
			id="sbw-max"
			type="number"
			min="1"
			max="100"
			step="1"
			bind:value={criteria.maxMatchesPerEvent}
			class={inputClass}
		/>
	</div>
</div>
