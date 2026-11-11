<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Ship, Compass, GitCompare, SlidersHorizontal, Bookmark, Plus } from '@lucide/svelte';

	interface Props {
		totalCount: number;
		comparisonCount: number;
		activeFilterCount: number;
		/**
		 * True while the first results fetch is still in flight. Used to
		 * suppress the misleading "0 active listings" subtitle on initial
		 * load (T-0451 I).
		 */
		isInitialLoading?: boolean;
		onBrowseModels: () => void;
		onCompare: () => void;
		onToggleFilters: () => void;
		onSaveSearch: () => void;
		onSubmitListing: () => void;
	}

	const {
		totalCount,
		comparisonCount,
		activeFilterCount,
		isInitialLoading = false,
		onBrowseModels,
		onCompare,
		onToggleFilters,
		onSaveSearch,
		onSubmitListing,
	}: Props = $props();
</script>

<div class="bg-gradient-to-r from-ocean-50 via-aqua-50/50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-b border-ocean-100 dark:border-transparent relative overflow-hidden">
	<div class="absolute inset-0 bg-wave-pattern opacity-20 hidden dark:block"></div>

	<div class="container-wide py-6 lg:py-8 relative z-10">
		<div class="text-center mb-4">
			<div class="inline-flex items-center gap-3 mb-3">
				<div class="w-12 h-12 bg-ocean-100 dark:bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm border border-ocean-200 dark:border-white/30">
					<Ship class="w-6 h-6 text-ocean-600 dark:text-white" />
				</div>
				<h1 class="text-2xl md:text-3xl lg:text-4xl font-bold text-neutral-900 dark:text-white dark:drop-shadow-lg">
					Boats For Sale
				</h1>
			</div>
			<p class="text-base md:text-lg text-neutral-600 dark:text-white/90 font-medium dark:drop-shadow">
				{#if isInitialLoading && totalCount === 0}
					<!-- T-0451 I: don't lie with a "0 active listings" headline while
					     the first results fetch is still in flight. -->
					Loading the latest active listings — search, filter &amp; compare
				{:else}
					<span class="font-bold text-neutral-900 dark:text-white">{totalCount.toLocaleString()}</span> active listings — search, filter &amp; compare
				{/if}
			</p>
		</div>

		<div class="flex flex-wrap justify-center gap-3">
			<Button
				onclick={onBrowseModels}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<Compass class="w-5 h-5 mr-3" />
				Browse Models
			</Button>

			<Button
				onclick={onCompare}
				disabled={comparisonCount < 2}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold disabled:opacity-50"
			>
				<GitCompare class="w-5 h-5 mr-3" />
				Compare Listings
				{#if comparisonCount > 0}
					<Badge class="ml-3 bg-coral-500 text-white border-0 animate-pulse">{comparisonCount}</Badge>
				{/if}
			</Button>

			<Button
				onclick={onToggleFilters}
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<SlidersHorizontal class="w-5 h-5 mr-3" />
				Smart Filters
				{#if activeFilterCount > 0}
					<Badge class="ml-3 bg-coral-500 text-white border-0 animate-pulse">{activeFilterCount}</Badge>
				{/if}
			</Button>

			<Button
				onclick={onSaveSearch}
				data-testid="save-search-btn"
				class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
			>
				<Bookmark class="w-5 h-5 mr-3" />
				Save Search
			</Button>

			<Button
				onclick={onSubmitListing}
				class="bg-coral-500 hover:bg-coral-600 text-white hover:scale-105 shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold border-0"
			>
				<Plus class="w-5 h-5 mr-3" />
				Submit Listing
			</Button>
		</div>
	</div>
</div>
