<script lang="ts">
	import { DollarSign, Ruler, Calendar, MapPin, Tag, Search, Link2 } from '@lucide/svelte';
	import type { SavedSearchWatchCriteria } from '$lib/services/apiService';

	interface Props {
		criteria: SavedSearchWatchCriteria;
	}

	let { criteria = $bindable() }: Props = $props();

	$effect(() => {
		if (!criteria || typeof criteria !== 'object') {
			criteria = {
				triggerOnNewListing: true,
				triggerOnUpdatedListing: true,
				triggerOnPriceChange: false
			};
		}
	});

	// Chip-list helpers — we render CSV text inputs for list fields.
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

	let makesText = $state(joinCsv(criteria?.makes));
	let modelsText = $state(joinCsv(criteria?.models));
	let boatTypesText = $state(joinCsv(criteria?.boatTypes));
	let locationsText = $state(joinCsv(criteria?.locations));

	$effect(() => {
		if (!criteria) return;
		criteria.makes = splitCsv(makesText);
		criteria.models = splitCsv(modelsText);
		criteria.boatTypes = splitCsv(boatTypesText);
		criteria.locations = splitCsv(locationsText);
	});

	const inputClass =
		'w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all';
	const labelClass =
		'flex items-center gap-1.5 text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1';

	let linkedMode = $derived(criteria?.savedSearchId != null);
</script>

<div class="space-y-3">
	{#if linkedMode}
		<div
			class="flex items-start gap-2 p-3 rounded-lg bg-ocean-50 dark:bg-ocean-900/20 border border-ocean-200 dark:border-ocean-800 text-sm text-ocean-800 dark:text-ocean-200"
		>
			<Link2 class="w-4 h-4 mt-0.5 shrink-0" />
			<span>
				Linked to saved search #{criteria?.savedSearchId}. Filter criteria are inherited from the
				saved search — edit the search itself to change filters.
			</span>
		</div>
	{:else}
		<div>
			<label for="ssw-makes" class={labelClass}><Tag class="w-4 h-4" /> Makes</label>
			<input
				id="ssw-makes"
				type="text"
				bind:value={makesText}
				placeholder="Comma-separated (e.g. Beneteau, Catalina)"
				class={inputClass}
			/>
		</div>
		<div>
			<label for="ssw-models" class={labelClass}><Tag class="w-4 h-4" /> Models</label>
			<input
				id="ssw-models"
				type="text"
				bind:value={modelsText}
				placeholder="Comma-separated (e.g. Oceanis 45, 400)"
				class={inputClass}
			/>
		</div>
		<div>
			<label for="ssw-types" class={labelClass}><Tag class="w-4 h-4" /> Boat types</label>
			<input
				id="ssw-types"
				type="text"
				bind:value={boatTypesText}
				placeholder="Comma-separated (e.g. Sloop, Catamaran)"
				class={inputClass}
			/>
		</div>

		<div class="grid grid-cols-2 gap-3">
			<div>
				<label for="ssw-min-price" class={labelClass}>
					<DollarSign class="w-4 h-4" /> Min price
				</label>
				<input
					id="ssw-min-price"
					type="number"
					min="0"
					bind:value={criteria.minPrice}
					class={inputClass}
				/>
			</div>
			<div>
				<label for="ssw-max-price" class={labelClass}>
					<DollarSign class="w-4 h-4" /> Max price
				</label>
				<input
					id="ssw-max-price"
					type="number"
					min="0"
					bind:value={criteria.maxPrice}
					class={inputClass}
				/>
			</div>
		</div>

		<div class="grid grid-cols-2 gap-3">
			<div>
				<label for="ssw-min-len" class={labelClass}>
					<Ruler class="w-4 h-4" /> Min length (ft)
				</label>
				<input
					id="ssw-min-len"
					type="number"
					min="0"
					bind:value={criteria.minLength}
					class={inputClass}
				/>
			</div>
			<div>
				<label for="ssw-max-len" class={labelClass}>
					<Ruler class="w-4 h-4" /> Max length (ft)
				</label>
				<input
					id="ssw-max-len"
					type="number"
					min="0"
					bind:value={criteria.maxLength}
					class={inputClass}
				/>
			</div>
		</div>

		<div class="grid grid-cols-2 gap-3">
			<div>
				<label for="ssw-min-year" class={labelClass}>
					<Calendar class="w-4 h-4" /> Min year
				</label>
				<input
					id="ssw-min-year"
					type="number"
					min="1900"
					max="2100"
					bind:value={criteria.minYear}
					class={inputClass}
				/>
			</div>
			<div>
				<label for="ssw-max-year" class={labelClass}>
					<Calendar class="w-4 h-4" /> Max year
				</label>
				<input
					id="ssw-max-year"
					type="number"
					min="1900"
					max="2100"
					bind:value={criteria.maxYear}
					class={inputClass}
				/>
			</div>
		</div>

		<div>
			<label for="ssw-locations" class={labelClass}><MapPin class="w-4 h-4" /> Locations</label>
			<input
				id="ssw-locations"
				type="text"
				bind:value={locationsText}
				placeholder="Comma-separated (e.g. Florida, California)"
				class={inputClass}
			/>
		</div>

		<div>
			<label for="ssw-keywords" class={labelClass}><Search class="w-4 h-4" /> Keywords</label>
			<input
				id="ssw-keywords"
				type="text"
				bind:value={criteria.keywords}
				placeholder="Free-text search terms"
				class={inputClass}
			/>
		</div>
	{/if}

	<div class="space-y-2 pt-2 border-t border-neutral-200 dark:border-neutral-700">
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.triggerOnNewListing} class="rounded" />
			New listings
		</label>
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.triggerOnUpdatedListing} class="rounded" />
			Updated listings
		</label>
		<label class="flex items-center gap-2 text-sm text-neutral-700 dark:text-neutral-300">
			<input type="checkbox" bind:checked={criteria.triggerOnPriceChange} class="rounded" />
			Price changes on matched listings
		</label>
	</div>
</div>
