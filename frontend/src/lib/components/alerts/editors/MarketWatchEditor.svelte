<script lang="ts">
	import { TrendingUp, Boxes, Hash, Clock } from '@lucide/svelte';
	import type { MarketWatchCriteria } from '$lib/services/apiService';

	interface Props {
		criteria: MarketWatchCriteria;
	}

	let { criteria = $bindable() }: Props = $props();

	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = {
				target: { $type: 'segment', segmentKey: '' },
				priceMovementThresholdPct: 10,
				inventoryMovementThresholdPct: 25,
				aggregationWindow: '30d'
			};
		}
		if (!criteria.target) {
			criteria.target = { $type: 'segment', segmentKey: '' };
		}
		if (!criteria.aggregationWindow) {
			criteria.aggregationWindow = '30d';
		}
	});

	const inputClass =
		'w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all';
	const labelClass =
		'flex items-center gap-1.5 text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1';
</script>

<div class="space-y-3">
	{#if criteria.target.$type === 'segment'}
		<div>
			<label for="mw-segment" class={labelClass}><Hash class="w-4 h-4" /> Segment key</label>
			<input
				id="mw-segment"
				type="text"
				bind:value={criteria.target.segmentKey}
				placeholder="e.g. Beneteau|Oceanis 45|40-45|2015-2020|Europe"
				class={inputClass}
			/>
			<p class="mt-1 text-xs text-neutral-500 dark:text-neutral-400">
				Pick a segment from the alerts page picker — it lists segments the rolling-trend
				aggregator has seen.
			</p>
		</div>
	{/if}

	<div>
		<label for="mw-price-thresh" class={labelClass}>
			<TrendingUp class="w-4 h-4" /> Price movement threshold ({criteria?.priceMovementThresholdPct ??
				0}%)
		</label>
		<input
			id="mw-price-thresh"
			type="range"
			min="0"
			max="100"
			step="0.5"
			bind:value={criteria.priceMovementThresholdPct}
			class="w-full accent-ocean-600"
		/>
	</div>

	<div>
		<label for="mw-inv-thresh" class={labelClass}>
			<Boxes class="w-4 h-4" /> Inventory movement threshold ({criteria?.inventoryMovementThresholdPct ??
				0}%)
		</label>
		<input
			id="mw-inv-thresh"
			type="range"
			min="0"
			max="100"
			step="0.5"
			bind:value={criteria.inventoryMovementThresholdPct}
			class="w-full accent-ocean-600"
		/>
	</div>

	<div>
		<label for="mw-window" class={labelClass}>
			<Clock class="w-4 h-4" /> Aggregation window
		</label>
		<select id="mw-window" bind:value={criteria.aggregationWindow} class={inputClass}>
			<option value="30d">30 days</option>
			<option value="90d">90 days</option>
		</select>
	</div>
</div>
