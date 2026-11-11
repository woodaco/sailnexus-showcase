<script lang="ts">
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Sailboat, GitCompare, SlidersHorizontal, Bookmark, Plus } from '@lucide/svelte';
	import SaveAndAlertButton from '$lib/components/alerts/SaveAndAlertButton.svelte';
	import type { BoatFilters } from '$lib/types/boat';

	type Props = {
		totalBoats: number;
		selectedBoatsCount: number;
		hasActiveFilters: boolean;
		filters: BoatFilters;
		searchQuery: string;
		onToggleComparison: () => void;
		onToggleFilters: () => void;
		onShowSaveSearch: () => void;
		onSubmitModel: () => void;
	};

	let {
		totalBoats,
		selectedBoatsCount,
		hasActiveFilters,
		filters,
		searchQuery,
		onToggleComparison,
		onToggleFilters,
		onShowSaveSearch,
		onSubmitModel
	}: Props = $props();
</script>

<div
	class="bg-gradient-to-r from-ocean-50 via-aqua-50/50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-b border-ocean-100 dark:border-transparent relative overflow-hidden"
>
	<div class="absolute inset-0 bg-wave-pattern opacity-20 hidden dark:block"></div>
	<div class="absolute inset-0 bg-gradient-to-r from-black/20 to-transparent hidden dark:block"></div>

	<div class="container-wide py-6 lg:py-8 relative z-10">
		<div class="text-center mb-4">
			<div class="inline-flex items-center gap-3 mb-3">
				<div
					class="w-12 h-12 bg-ocean-100 dark:bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm border border-ocean-200 dark:border-white/30"
				>
					<Sailboat class="w-6 h-6 text-ocean-600 dark:text-white" />
				</div>
				<div class="text-left">
					<h1
						class="text-2xl md:text-3xl lg:text-4xl font-bold text-neutral-900 dark:text-white dark:drop-shadow-lg"
					>
						Boat Models
					</h1>
					<p class="text-base md:text-lg text-neutral-600 dark:text-white/90 font-medium dark:drop-shadow">
						<span
							>Browse <span class="font-bold text-neutral-900 dark:text-white"
								>{totalBoats.toLocaleString()}</span
							> boat models — specs, ratios &amp; linked listings</span
						>
					</p>
				</div>
			</div>
		</div>

		<div class="flex flex-wrap justify-center gap-3 mt-4">
			<Button.Root
				variant="secondary"
				size="default"
				onclick={onToggleComparison}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold relative"
			>
				<GitCompare class="w-4 h-4 mr-2" />
				Compare Models
				{#if selectedBoatsCount > 0}
					<Badge class="ml-2 bg-coral-500 text-white border-0 animate-pulse">{selectedBoatsCount}</Badge>
				{/if}
			</Button.Root>

			<Button.Root
				variant="secondary"
				size="default"
				onclick={onToggleFilters}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<SlidersHorizontal class="w-4 h-4 mr-2" />
				Smart Filters
				{#if hasActiveFilters}
					<Badge class="ml-2 bg-yellow-500 text-white border-0 animate-pulse">Active</Badge>
				{/if}
			</Button.Root>

			<Button.Root
				variant="secondary"
				size="default"
				onclick={onShowSaveSearch}
				data-testid="save-search-btn"
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<Bookmark class="w-4 h-4 mr-2" />
				Save Search
			</Button.Root>

			<SaveAndAlertButton searchFilters={{ ...filters, search: searchQuery }} />

			<Button.Root
				size="default"
				onclick={onSubmitModel}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<Plus class="w-4 h-4 mr-2" />
				Submit Model
			</Button.Root>
		</div>
	</div>
</div>
