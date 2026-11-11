<script lang="ts">
	import { DollarSign, Percent, Activity, RotateCcw, UserCog } from '@lucide/svelte';
	import type { BoatWatchCriteria } from '$lib/services/apiService';

	interface Props {
		criteria: BoatWatchCriteria;
	}

	let { criteria = $bindable() }: Props = $props();

	// Ensure required shape — runes-reactive default fill.
	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = { mode: 'default' };
		} else if (!criteria.mode) {
			criteria.mode = 'default';
		}
	});

	const inputClass =
		'w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all';
	const labelClass =
		'flex items-center gap-1.5 text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1';
</script>

<div class="space-y-3">
	<div class="grid grid-cols-2 gap-3">
		<div>
			<label for="bw-basis" class={labelClass}>
				<DollarSign class="w-4 h-4" /> Basis price
			</label>
			<input
				id="bw-basis"
				type="number"
				min="0"
				step="1"
				bind:value={criteria.basisPrice}
				placeholder="e.g. 125000"
				class={inputClass}
			/>
		</div>
		<div>
			<label for="bw-drop-abs" class={labelClass}>
				<DollarSign class="w-4 h-4" /> Drop threshold ($)
			</label>
			<input
				id="bw-drop-abs"
				type="number"
				min="0"
				step="1"
				bind:value={criteria.priceDropAbs}
				placeholder="e.g. 5000"
				class={inputClass}
			/>
		</div>
	</div>

	<div>
		<label for="bw-drop-pct" class={labelClass}>
			<Percent class="w-4 h-4" /> Drop threshold (%)
		</label>
		<input
			id="bw-drop-pct"
			type="number"
			min="0"
			max="100"
			step="0.5"
			bind:value={criteria.priceDropPct}
			placeholder="e.g. 5"
			class={inputClass}
		/>
	</div>

	<div class="space-y-2 pt-2 border-t border-neutral-200 dark:border-neutral-700">
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.watchAnyPriceChange} class="rounded" />
			<Activity class="w-4 h-4" /> Notify on any price change
		</label>
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.watchListingRemoved} class="rounded" />
			Notify if listing is removed
		</label>
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.watchListingReturned} class="rounded" />
			<RotateCcw class="w-4 h-4" /> Notify if listing returns
		</label>
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.watchSellerActivity} class="rounded" />
			<UserCog class="w-4 h-4" /> Notify on seller activity
		</label>
	</div>
</div>
