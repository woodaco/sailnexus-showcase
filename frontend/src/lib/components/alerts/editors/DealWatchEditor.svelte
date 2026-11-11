<script lang="ts">
	import { Trophy, DollarSign, Ruler, MapPin, Tag, Gauge } from '@lucide/svelte';
	import type { DealWatchCriteria } from '$lib/services/apiService';

	interface Props {
		criteria: DealWatchCriteria;
	}

	let { criteria = $bindable() }: Props = $props();

	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = { minDealScore: 75, marketPosition: 'any' };
		}
	});

	function joinCsv(v: string[] | undefined | null): string {
		return Array.isArray(v) ? v.join(', ') : '';
	}
	function splitCsv(v: string): string[] | undefined {
		const parts = v
			.split(',')
			.map((p) => p.trim())
			.filter(Boolean);
		return parts.length ? parts : undefined;
	}

	let boatTypesText = $state(joinCsv(criteria?.boatTypes));
	let locationsText = $state(joinCsv(criteria?.locations));

	$effect(() => {
		if (!criteria) return;
		criteria.boatTypes = splitCsv(boatTypesText);
		criteria.locations = splitCsv(locationsText);
	});

	const inputClass =
		'w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all';
	const labelClass =
		'flex items-center gap-1.5 text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1';
</script>

<div class="space-y-3">
	<div>
		<label for="dw-score" class={labelClass}>
			<Trophy class="w-4 h-4" /> Minimum deal score ({criteria?.minDealScore ?? 0})
		</label>
		<input
			id="dw-score"
			type="range"
			min="0"
			max="100"
			step="1"
			bind:value={criteria.minDealScore}
			class="w-full accent-ocean-600"
		/>
	</div>

	<div>
		<label for="dw-cond" class={labelClass}>
			<Gauge class="w-4 h-4" /> Minimum condition score
		</label>
		<input
			id="dw-cond"
			type="number"
			min="0"
			max="100"
			step="1"
			bind:value={criteria.minConditionScore}
			placeholder="Optional (0–100)"
			class={inputClass}
		/>
	</div>

	<div>
		<label for="dw-pos" class={labelClass}>Market position</label>
		<select id="dw-pos" bind:value={criteria.marketPosition} class={inputClass}>
			<option value="any">Any</option>
			<option value="undervalued">Undervalued only</option>
			<option value="fair">Fair</option>
		</select>
	</div>

	<div class="grid grid-cols-2 gap-3">
		<div>
			<label for="dw-min-price" class={labelClass}>
				<DollarSign class="w-4 h-4" /> Min price
			</label>
			<input
				id="dw-min-price"
				type="number"
				min="0"
				bind:value={criteria.minPrice}
				class={inputClass}
			/>
		</div>
		<div>
			<label for="dw-max-price" class={labelClass}>
				<DollarSign class="w-4 h-4" /> Max price
			</label>
			<input
				id="dw-max-price"
				type="number"
				min="0"
				bind:value={criteria.maxPrice}
				class={inputClass}
			/>
		</div>
	</div>

	<div class="grid grid-cols-2 gap-3">
		<div>
			<label for="dw-min-len" class={labelClass}>
				<Ruler class="w-4 h-4" /> Min length (ft)
			</label>
			<input
				id="dw-min-len"
				type="number"
				min="0"
				bind:value={criteria.minLength}
				class={inputClass}
			/>
		</div>
		<div>
			<label for="dw-max-len" class={labelClass}>
				<Ruler class="w-4 h-4" /> Max length (ft)
			</label>
			<input
				id="dw-max-len"
				type="number"
				min="0"
				bind:value={criteria.maxLength}
				class={inputClass}
			/>
		</div>
	</div>

	<div>
		<label for="dw-types" class={labelClass}><Tag class="w-4 h-4" /> Boat types</label>
		<input
			id="dw-types"
			type="text"
			bind:value={boatTypesText}
			placeholder="Comma-separated (e.g. Sloop, Catamaran)"
			class={inputClass}
		/>
	</div>

	<div>
		<label for="dw-locs" class={labelClass}><MapPin class="w-4 h-4" /> Locations</label>
		<input
			id="dw-locs"
			type="text"
			bind:value={locationsText}
			placeholder="Comma-separated regions"
			class={inputClass}
		/>
	</div>
</div>
