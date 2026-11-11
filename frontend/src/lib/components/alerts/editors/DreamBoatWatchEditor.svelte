<script lang="ts">
	import { Anchor, DollarSign, Calendar, Ruler, MapPin, Tag } from '@lucide/svelte';
	import type { DreamBoatWatchCriteria } from '$lib/services/apiService';

	interface Props {
		criteria: DreamBoatWatchCriteria;
	}

	let { criteria = $bindable() }: Props = $props();

	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = { make: '' };
		}
		if (typeof criteria.make !== 'string') {
			criteria.make = '';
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
			<label for="db-make" class={labelClass}><Tag class="w-4 h-4" /> Make*</label>
			<input
				id="db-make"
				type="text"
				bind:value={criteria.make}
				placeholder="e.g. Catalina"
				class={inputClass}
				required
			/>
		</div>
		<div>
			<label for="db-model" class={labelClass}><Anchor class="w-4 h-4" /> Model</label>
			<input
				id="db-model"
				type="text"
				bind:value={criteria.model}
				placeholder="e.g. 380"
				class={inputClass}
			/>
		</div>
	</div>

	<div>
		<label for="db-max-price" class={labelClass}>
			<DollarSign class="w-4 h-4" /> Max price
		</label>
		<input
			id="db-max-price"
			type="number"
			min="0"
			bind:value={criteria.maxPrice}
			class={inputClass}
		/>
	</div>

	<div class="grid grid-cols-2 gap-3">
		<div>
			<label for="db-min-year" class={labelClass}>
				<Calendar class="w-4 h-4" /> Min year
			</label>
			<input
				id="db-min-year"
				type="number"
				min="1900"
				max="2100"
				bind:value={criteria.minYear}
				class={inputClass}
			/>
		</div>
		<div>
			<label for="db-max-year" class={labelClass}>
				<Calendar class="w-4 h-4" /> Max year
			</label>
			<input
				id="db-max-year"
				type="number"
				min="1900"
				max="2100"
				bind:value={criteria.maxYear}
				class={inputClass}
			/>
		</div>
	</div>

	<div class="grid grid-cols-2 gap-3">
		<div>
			<label for="db-min-len" class={labelClass}>
				<Ruler class="w-4 h-4" /> Min length (ft)
			</label>
			<input
				id="db-min-len"
				type="number"
				min="0"
				bind:value={criteria.minLengthFeet}
				class={inputClass}
			/>
		</div>
		<div>
			<label for="db-max-len" class={labelClass}>
				<Ruler class="w-4 h-4" /> Max length (ft)
			</label>
			<input
				id="db-max-len"
				type="number"
				min="0"
				bind:value={criteria.maxLengthFeet}
				class={inputClass}
			/>
		</div>
	</div>

	<div>
		<label for="db-region" class={labelClass}><MapPin class="w-4 h-4" /> Region</label>
		<input
			id="db-region"
			type="text"
			bind:value={criteria.region}
			placeholder="ISO country code or region tag (optional)"
			class={inputClass}
		/>
	</div>
</div>
